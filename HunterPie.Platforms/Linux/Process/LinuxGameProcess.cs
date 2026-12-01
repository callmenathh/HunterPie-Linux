using HunterPie.Core.Domain.Enums;
using HunterPie.Core.Domain.Memory;
using HunterPie.Core.Domain.Process.Entity;
using HunterPie.Core.Extensions;
using SystemProcess = System.Diagnostics.Process;

namespace HunterPie.Platforms.Linux.Process;

internal class LinuxGameProcess : IGameProcess, IDisposable
{
    public required SystemProcess SystemProcess { get; init; }
    public required int Pid { get; init; }
    public required ulong StartTime { get; init; }
    public required string Name { get; init; }
    public required GameProcessType Type { get; init; }
    public required IMemoryAsync Memory { get; init; }

    public event EventHandler<EventArgs>? Focus;
    public event EventHandler<EventArgs>? Blur;

    public bool HasExited => !ProcFs.IsAlive(Pid, StartTime);

    public Task UpdateAsync()
    {
        // There is no portable way to know which window is focused on Wayland,
        // so the game is always considered focused. The overlay is expected to run
        // inside the same gamescope session or as an always-on-top window.
        this.Dispatch(Focus, EventArgs.Empty);

        return Task.CompletedTask;
    }

    public void Dispose() => SystemProcess.Dispose();
}
