using HunterPie.Core.Client;
using HunterPie.Core.Client.Localization;
using HunterPie.Core.Domain.Mapper;
using HunterPie.Core.Domain.Mapper.Internal;
using HunterPie.Core.Domain.Process.Internal;
using HunterPie.Core.Game;
using HunterPie.Core.Observability.Logging;
using HunterPie.DI;
using HunterPie.DI.Module;
using HunterPie.DI.Registry;
using HunterPie.Integrations.Datasources.MonsterHunterRise.Services;
using HunterPie.Integrations.Services;
using HunterPie.Platforms.Linux;
using HunterPie.Platforms.Linux.Logging;

namespace HunterPie.Linux.Host;

/// <summary>
/// Headless HunterPie runtime for Linux: bootstraps mappers, logging and DI (what the WPF App does on Windows),
/// waits for a supported game and keeps a live <see cref="Context"/> while it runs.
/// </summary>
public sealed class GameSession : IDisposable
{
    private static int _bootstrapped;

    private readonly IControllableWatcherService _watcher;
    private readonly IGameContextService _contextService;
    private readonly ScanService _scanService;
    private CancellationTokenSource? _cts;

    public ILogger Logger { get; } = LoggerFactory.Create();
    public ILocalizationRepository Localization { get; }

    /// <summary>The current game context, null while no game is attached.</summary>
    public Context? Context { get; private set; }

    public event Action<Context>? Attached;
    public event Action? Detached;

    private GameSession()
    {
        _watcher = DependencyContainer.Get<IControllableWatcherService>();
        _contextService = DependencyContainer.Get<IGameContextService>();
        _scanService = DependencyContainer.Get<ScanService>();
        Localization = DependencyContainer.Get<ILocalizationRepository>();

        _watcher.ProcessStart += (_, e) =>
        {
            try
            {
                _cts = new CancellationTokenSource();
                Context = _contextService.Get(e.Game);
                _scanService.Start(_cts.Token);
                Logger.Info($"Attached to {e.Game.Name}");
                Attached?.Invoke(Context);
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to create game context: {ex}");
            }
        };

        _watcher.ProcessExit += (_, _) =>
        {
            _cts?.Cancel();
            Context?.Dispose();
            Context = null;
            Logger.Info("Game closed");
            Detached?.Invoke();
        };
    }

    /// <summary>Initializes HunterPie's core services. Safe to call more than once.</summary>
    public static void Bootstrap()
    {
        if (Interlocked.Exchange(ref _bootstrapped, 1) == 1)
            return;

        MapFactory.Add(new GameTypeToGameProcessMapper());
        MapFactory.Add(new XmlNodeToAbnormalityDefinitionMapper(new MHRAbnormalityFlagTypeParser()));
        MapFactory.Add(new GameProcessToGameTypeMapper());
        MapFactory.Add(new XmlNodeToMonsterDefinitionMapper());
        MapFactory.Add(new XmlNodeToMonsterPartDefinitionMapper());
        MapFactory.Add(new XmlNodeToMonsterSizeDefinitionMapper());
        MapFactory.Add(new XmlNodeToAilmentDefinitionMapper());

        // Loggers only print once the client config exists (and building it needs the mappers above)
        _ = ClientConfig.Config;
        LoggerFactory.Add(new LinuxNativeLogWriter());

        var registry = new DependencyRegistry();
        IEnumerable<IDependencyModule> modules = new[]
            {
                typeof(GameContextProvider).Assembly,
                typeof(LinuxPlatformModule).Assembly,
                typeof(HostModule).Assembly
            }
            .SelectMany(asm => asm.GetTypes())
            .Where(t => typeof(IDependencyModule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
            .Select(t => (IDependencyModule)Activator.CreateInstance(t)!);

        foreach (IDependencyModule module in modules)
            module.Register(registry);

        DependencyContainer.SetRegistry(registry);
    }

    /// <summary>Bootstraps (if needed) and starts watching for games.</summary>
    public static GameSession Start()
    {
        Bootstrap();
        var session = new GameSession();
        session._watcher.Start();
        return session;
    }

    public void Dispose()
    {
        _cts?.Cancel();
        Context?.Dispose();
        (_watcher as IDisposable)?.Dispose();
    }
}
