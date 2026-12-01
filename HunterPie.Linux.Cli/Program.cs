using HunterPie.Core.Client;
using HunterPie.Core.Domain.Mapper;
using HunterPie.Core.Domain.Mapper.Internal;
using HunterPie.Core.Domain.Process.Events;
using HunterPie.Core.Domain.Process.Internal;
using HunterPie.Core.Game;
using HunterPie.Core.Game.Entity.Enemy;
using HunterPie.Core.Observability.Logging;
using HunterPie.DI;
using HunterPie.DI.Module;
using HunterPie.DI.Registry;
using HunterPie.Integrations.Datasources.MonsterHunterRise.Services;
using HunterPie.Integrations.Services;
using HunterPie.Linux.Cli;
using HunterPie.Platforms.Linux;
using HunterPie.Platforms.Linux.Logging;
using System.Diagnostics;
using System.Text;

// Usage:
//   HunterPie.Linux.Cli              -> wait for the game and show a live monster table
//   HunterPie.Linux.Cli --log        -> same, but only log (no screen redraw)
//   HunterPie.Linux.Cli doctor [exe] -> check permissions, game version and memory reading
//   HunterPie.Linux.Cli run -- CMD   -> start CMD (e.g. Steam's %command%) as a child, then attach.
//                                      Being the game's ancestor grants ptrace access with ptrace_scope=1.

if (args.FirstOrDefault() == "doctor")
    return Doctor.Run(args.ElementAtOrDefault(1));

bool logOnly = args.Contains("--log");
Process? child = null;

int separator = Array.IndexOf(args, "--");
if (args.FirstOrDefault() == "run")
{
    if (separator < 0 || separator == args.Length - 1)
    {
        Console.Error.WriteLine("usage: HunterPie.Linux.Cli run -- <command...>");
        return 2;
    }

    var psi = new ProcessStartInfo(args[separator + 1]) { UseShellExecute = false };
    foreach (string arg in args[(separator + 2)..])
        psi.ArgumentList.Add(arg);

    child = Process.Start(psi);
    logOnly = true;
}

MapFactory.Add(new GameTypeToGameProcessMapper());
MapFactory.Add(new XmlNodeToAbnormalityDefinitionMapper(new MHRAbnormalityFlagTypeParser()));
MapFactory.Add(new GameProcessToGameTypeMapper());
MapFactory.Add(new XmlNodeToMonsterDefinitionMapper());
MapFactory.Add(new XmlNodeToMonsterPartDefinitionMapper());
MapFactory.Add(new XmlNodeToMonsterSizeDefinitionMapper());
MapFactory.Add(new XmlNodeToAilmentDefinitionMapper());

// Loggers only print once the client config exists (and it needs the mappers above)
_ = ClientConfig.Config;
LoggerFactory.Add(new LinuxNativeLogWriter());
ILogger logger = LoggerFactory.Create();


var registry = new DependencyRegistry();
foreach (IDependencyModule module in new[]
         {
             typeof(GameContextProvider).Assembly,
             typeof(LinuxPlatformModule).Assembly,
             typeof(CliModule).Assembly
         }
         .SelectMany(asm => asm.GetTypes())
         .Where(t => typeof(IDependencyModule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
         .Select(t => (IDependencyModule)Activator.CreateInstance(t)!))
    module.Register(registry);

DependencyContainer.SetRegistry(registry);

var watcher = DependencyContainer.Get<IControllableWatcherService>();
var contextService = DependencyContainer.Get<IGameContextService>();
var scanService = DependencyContainer.Get<ScanService>();

Context? context = null;
CancellationTokenSource? cts = null;

watcher.ProcessStart += (_, e) =>
{
    try
    {
        cts = new CancellationTokenSource();
        context = contextService.Get(e.Game);
        scanService.Start(cts.Token);
        logger.Info($"Attached to {e.Game.Name}");

        context.Game.OnMonsterSpawn += (_, m) => logger.Info($"Monster spawned: {m.Name}");
        context.Game.OnMonsterDespawn += (_, m) => logger.Info($"Monster despawned: {m.Name}");
        context.Game.Player.OnLogin += (_, _) => logger.Info($"Player logged in: {context.Game.Player.Name}");
        context.Game.Player.OnStageUpdate += (_, _) => logger.Info($"Stage: {context.Game.Player.StageId}");
    }
    catch (Exception ex)
    {
        logger.Error($"Failed to create game context: {ex}");
    }
};

watcher.ProcessExit += (_, _) =>
{
    cts?.Cancel();
    context?.Dispose();
    context = null;
    logger.Info("Game closed");
};

watcher.Start();

using var exit = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; exit.Cancel(); };

while (!exit.IsCancellationRequested)
{
    if (child is { HasExited: true })
        break;

    if (!logOnly && context is { } ctx)
        Render(ctx);

    try { await Task.Delay(500, exit.Token); } catch (OperationCanceledException) { }
}

return child?.ExitCode ?? 0;

static void Render(Context ctx)
{
    var sb = new StringBuilder();
    sb.Append("\x1b[H\x1b[2J");
    sb.AppendLine($"HunterPie (Linux CLI) — {ctx.Process.Name}   [Ctrl+C to quit]");
    sb.AppendLine(new string('─', 72));

    try
    {
        var player = ctx.Game.Player;
        sb.AppendLine($"Hunter: {player.Name}  HR {player.HighRank}  Stage {player.StageId}  " +
                      $"HP {player.Health.Current:0}/{player.Health.Max:0}  Weapon {player.Weapon.Id}");
        sb.AppendLine($"Quest time: {TimeSpan.FromSeconds(ctx.Game.TimeElapsed):mm\\:ss}   World time: {ctx.Game.WorldTime}");
        sb.AppendLine();

        foreach (IMonster monster in ctx.Game.Monsters.ToArray())
        {
            float pct = monster.MaxHealth > 0 ? monster.Health / monster.MaxHealth : 0;
            string target = monster.Target.ToString();
            sb.AppendLine($"{monster.Name,-28} {Bar(pct, 24)} {monster.Health,8:0}/{monster.MaxHealth,-8:0} {pct,6:P0}" +
                          $"{(monster.IsEnraged ? "  ENRAGED" : "")}  [{monster.Crown}] [{target}]");

            if (monster.MaxStamina > 0)
                sb.AppendLine($"    Stamina {monster.Stamina:0}/{monster.MaxStamina:0}   Capture < {monster.CaptureThreshold:P0}");

            foreach (IMonsterPart part in monster.Parts.ToArray().Where(p => p.MaxHealth > 0))
                sb.AppendLine($"    · {part.Id,-24} {part.Health,7:0}/{part.MaxHealth,-7:0}");

            foreach (IMonsterAilment ailment in monster.Ailments.ToArray().Where(a => a.Counter > 0 || a.Timer > 0))
                sb.AppendLine($"    ~ {ailment.Id,-24} x{ailment.Counter} {ailment.Timer:0.0}s");
        }
    }
    catch (Exception ex)
    {
        sb.AppendLine($"(render error: {ex.Message})");
    }

    Console.Write(sb.ToString());
}

static string Bar(float pct, int width)
{
    int filled = (int)Math.Round(Math.Clamp(pct, 0, 1) * width);
    return "[" + new string('█', filled) + new string('░', width - filled) + "]";
}
