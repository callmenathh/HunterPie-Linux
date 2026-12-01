using HunterPie.Core.Address.Map;
using HunterPie.Core.Domain.Interfaces;
using HunterPie.Core.Domain.Process;
using HunterPie.Core.Domain.Process.Events;
using HunterPie.Core.Domain.Process.Exceptions;
using HunterPie.Core.Domain.Process.Internal;
using HunterPie.Core.Domain.Process.Service;
using HunterPie.Core.Extensions;
using HunterPie.Core.Observability.Logging;
using HunterPie.Platforms.Linux.Memory;
using SystemProcess = System.Diagnostics.Process;

namespace HunterPie.Platforms.Linux.Process;

/// <summary>
/// Finds Monster Hunter games running under Wine/Proton by scanning /proc.
/// </summary>
internal class LinuxProcessWatcher(IProcessAttachStrategy[] strategies) : IControllableWatcherService, IEventDispatcher, IDisposable
{
    private readonly ILogger _logger = LoggerFactory.Create();

    /// <summary>
    /// Without a window title we can't know when the game finished booting, so wait a bit
    /// after the process starts before attaching. Override with HUNTERPIE_ATTACH_DELAY (seconds).
    /// </summary>
    private static readonly TimeSpan AttachDelay = TimeSpan.FromSeconds(
        double.TryParse(Environment.GetEnvironmentVariable("HUNTERPIE_ATTACH_DELAY"), out double s) ? s : 15);

    private int _isWatching;
    private Timer? _timer;
    private readonly IProcessAttachStrategy[] _strategies = strategies;
    private readonly HashSet<(int, ulong)> _failedProcesses = new();
    private readonly HashSet<int> _waitingLogged = new();

    public LinuxGameProcess? CurrentProcess
    {
        get;
        private set
        {
            if (value == field)
                return;

            field?.Dispose();
            field = value;

            if (value is { })
                this.Dispatch(ProcessStart, new ProcessEventArgs { Game = value });
            else
                this.Dispatch(ProcessExit, EventArgs.Empty);
        }
    }

    public event EventHandler<ProcessEventArgs>? ProcessStart;
    public event EventHandler<EventArgs>? ProcessExit;

    public void Start()
    {
        foreach (IProcessAttachStrategy strategy in _strategies)
        {
            _logger.Info($"Waiting for process '{strategy.Name}' to start...");
            strategy.SetStatus(ProcessStatus.Waiting);
        }

        _timer = new Timer(Watch, null, TimeSpan.Zero, TimeSpan.FromMilliseconds(500));
    }

    private async void Watch(object? _)
    {
        if (Interlocked.Exchange(ref _isWatching, 1) == 1)
            return;

        try
        {
            if (CurrentProcess is { HasExited: true })
            {
                CurrentProcess = null;
                return;
            }

            if (CurrentProcess is { } current)
            {
                _strategies
                    .Where(it => it.Status != ProcessStatus.Hooked && it.Status != ProcessStatus.Paused)
                    .ForEach(it => it.SetStatus(ProcessStatus.Paused));

                await current.UpdateAsync();
                return;
            }

            ScanForGames();
        }
        catch (Exception err)
        {
            _logger.Error(err.ToString());
        }
        finally
        {
            Interlocked.Exchange(ref _isWatching, 0);
        }
    }

    private void ScanForGames()
    {
        foreach (int pid in ProcFs.EnumeratePids())
        {
            if (pid == Environment.ProcessId || ProcFs.ReadCmdline(pid) is not { } cmdline)
                continue;

            if (ProcFs.GetWindowsImageName(cmdline) is not { } imageName)
                continue;

            IProcessAttachStrategy? strategy = _strategies.FirstOrDefault(it =>
                it.Name.Equals(imageName, StringComparison.OrdinalIgnoreCase));

            if (strategy is null)
                continue;

            if (ProcFs.ReadStartTime(pid) is not { } startTime || _failedProcesses.Contains((pid, startTime)))
                continue;

            if (ProcFs.GetUptime(pid) is { } uptime && uptime < AttachDelay)
            {
                if (_waitingLogged.Add(pid))
                    _logger.Info($"Found {strategy.Name} (pid {pid}), waiting {AttachDelay.TotalSeconds:0}s for it to boot...");
                continue;
            }

            if (TryAttach(strategy, pid, startTime, cmdline))
                return;
        }
    }

    private bool TryAttach(IProcessAttachStrategy strategy, int pid, ulong startTime, string[] cmdline)
    {
        strategy.SetStatus(ProcessStatus.Waiting);
        SystemProcess? process = null;

        try
        {
            process = SystemProcess.GetProcessById(pid);
            var memory = new LinuxMemory(pid);

            (IntPtr baseAddress, string exePath) = ResolveModule(strategy.Name, pid, cmdline, memory);

            var info = new GameProcessInfo(
                Process: process,
                WindowTitle: null,
                FileVersion: PeVersionReader.GetFileVersion(exePath),
                ExecutablePath: exePath
            );

            _logger.Info($"Found {strategy.Name} (pid {pid}) at {exePath}, version {info.FileVersion ?? "unknown"}, base 0x{baseAddress:X}");

            if (!strategy.CanAttach(info))
            {
                process.Dispose();
                return false;
            }

            strategy.SetStatus(ProcessStatus.Hooked);
            AddressMap.Add("BASE", baseAddress);

            CurrentProcess = new LinuxGameProcess
            {
                SystemProcess = process,
                Pid = pid,
                StartTime = startTime,
                Name = strategy.Name,
                Type = strategy.Game,
                Memory = memory
            };

            return true;
        }
        catch (UnauthorizedAccessException err)
        {
            _logger.Error(err.Message);
        }
        catch (UnsupportedGamePatchException err)
        {
            _logger.Error($"Current version ({err.Version}) of {err.Game} is not supported.\n" +
                "This usually happens due to a new patch of the game that hasn't been mapped yet. " +
                "Pull the latest address maps from upstream HunterPie (see docs/LINUX.md).");
        }
        catch (Exception err)
        {
            _logger.Error($"Error details: {err}");
        }

        _failedProcesses.Add((pid, startTime));
        process?.Dispose();
        return false;
    }

    private static (IntPtr BaseAddress, string ExePath) ResolveModule(string name, int pid, string[] cmdline, LinuxMemory memory)
    {
        string exeName = name + ".exe";

        if (ProcFs.FindModule(pid, exeName) is { } module)
            return module;

        // Wine didn't mmap the image from the file (or maps aren't readable).
        // Find the exe next to the process' working directory and assume it was loaded at its preferred ImageBase.
        string cwdExe;
        try
        {
            cwdExe = Path.Combine(new DirectoryInfo($"/proc/{pid}/cwd").ResolveLinkTarget(true)?.FullName ?? "", exeName);
        }
        catch (Exception)
        {
            throw new UnauthorizedAccessException($"Can't inspect process {pid}. Missing permissions?");
        }

        if (!File.Exists(cwdExe))
            throw new FileNotFoundException($"Couldn't locate {exeName} for pid {pid} (argv0: {cmdline[0]})");

        if (PeVersionReader.GetImageBase(cwdExe) is not { } imageBase)
            throw new InvalidDataException($"Couldn't read ImageBase of {cwdExe}");

        byte[] mz = new byte[2];
        if (!memory.ReadRaw((IntPtr)imageBase, mz, 2) || mz[0] != 'M' || mz[1] != 'Z')
            throw new UnauthorizedAccessException(
                $"Couldn't read {exeName} memory at 0x{imageBase:X}. HunterPie needs ptrace access to the game (see docs/LINUX.md).");

        return ((IntPtr)imageBase, cwdExe);
    }

    public void Dispose()
    {
        _timer?.Dispose();
        CurrentProcess?.Dispose();
    }
}
