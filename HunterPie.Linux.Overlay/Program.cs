using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using HunterPie.DI;
using HunterPie.Linux.Host;
using HunterPie.Linux.Overlay.Platform;
using HunterPie.Linux.Overlay.Services;
using HunterPie.Linux.Overlay.ViewModels;
using HunterPie.Linux.Overlay.Views;
using System.Diagnostics;

namespace HunterPie.Linux.Overlay;

internal static class Program
{
    private const string Usage = """
        HunterPie overlay for Linux

          HunterPie.Linux.Overlay                  wait for the game and show the overlay
          HunterPie.Linux.Overlay run -- CMD...    start CMD (Steam's %command%) as a child, then attach
          HunterPie.Linux.Overlay --demo           show fake data (layout preview, no game needed)
          HunterPie.Linux.Overlay --snapshot F.png render the demo overlay to a PNG (no display needed)
          HunterPie.Linux.Overlay --size WxH       snapshot size (default 1920x1080)
          HunterPie.Linux.Overlay --demo-time S    snapshot at S seconds into the demo hunt

        Widget positions/options: ~/.config/HunterPie/linux-overlay.json
        """;

    [STAThread]
    public static int Main(string[] args)
    {
        string[] own = ChildLauncher.OwnArgs(args);

        if (own.Contains("--help") || own.Contains("-h"))
        {
            Console.WriteLine(Usage);
            return 0;
        }

        OverlayConfig config = OverlayConfig.Load();

        int snapshotIndex = Array.IndexOf(own, "--snapshot");
        if (snapshotIndex >= 0)
        {
            string output = own.ElementAtOrDefault(snapshotIndex + 1) ?? "overlay.png";
            (int w, int h) = ParseSize(own);
            return Snapshot(config, output, w, h, own);
        }

        Process? child;
        try
        {
            child = ChildLauncher.StartFromArgs(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        bool demo = own.Contains("--demo");
        IOverlayFeed feed;
        if (demo)
        {
            feed = new DemoFeed(startAtSeconds: 30);
        }
        else
        {
            GameSession session = GameSession.Start();
            feed = new LiveFeed(session, DependencyContainer.Get<GameStrings>());
        }

        Console.WriteLine($"[overlay] gamescope: {(X11Overlay.IsGamescope ? "yes" : "no")}, config: {OverlayConfig.FilePath}");

        App.WindowFactory = () => new OverlayWindow(
            new OverlayViewModel(config, showStatus: demo),
            feed,
            shouldClose: child is null ? null : () => child.HasExited);

        int code = BuildApp()
            .With(new X11PlatformOptions
            {
                // Software rendering keeps a 32-bit ARGB visual, which gamescope/compositors need for transparency.
                RenderingMode = Environment.GetEnvironmentVariable("HUNTERPIE_RENDER") == "glx"
                    ? [X11RenderingMode.Glx, X11RenderingMode.Software]
                    : [X11RenderingMode.Software],
                OverlayPopups = true
            })
            .UsePlatformDetect()
            .StartWithClassicDesktopLifetime(own);

        if (child is { HasExited: false })
            child.WaitForExit();

        return child?.ExitCode ?? code;
    }

    public static AppBuilder BuildApp() =>
        AppBuilder.Configure<App>()
            .WithInterFont()
            .LogToTrace();

    private static (int, int) ParseSize(string[] args)
    {
        int i = Array.IndexOf(args, "--size");
        if (i >= 0 && args.ElementAtOrDefault(i + 1)?.Split('x') is [var w, var h]
            && int.TryParse(w, out int width) && int.TryParse(h, out int height))
            return (width, height);

        return (1920, 1080);
    }

    private static int Snapshot(OverlayConfig config, string output, int width, int height, string[] args)
    {
        BuildApp()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .SetupWithoutStarting();

        double demoTime = double.TryParse(args.ElementAtOrDefault(Array.IndexOf(args, "--demo-time") + 1), out double dt) ? dt : 35;
        var feed = new DemoFeed(demoTime);
        var window = new OverlayWindow(new OverlayViewModel(config, showStatus: true), feed, backdrop: true)
        {
            Width = width,
            Height = height
        };

        window.Show();
        // Let the demo advance a bit so bars aren't all full
        Thread.Sleep(200);
        window.Tick();
        Dispatcher.UIThread.RunJobs();
        window.Layout();
        Dispatcher.UIThread.RunJobs();

        var frame = window.CaptureRenderedFrame();
        if (frame is null)
        {
            Console.Error.WriteLine("Failed to capture frame");
            return 1;
        }

        frame.Save(output);
        Console.WriteLine($"Saved {Path.GetFullPath(output)}");
        return 0;
    }
}
