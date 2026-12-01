using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using HunterPie.Linux.Overlay.Views;

namespace HunterPie.Linux.Overlay;

public partial class App : Application
{
    /// <summary>Set by Program before Avalonia starts.</summary>
    public static Func<OverlayWindow>? WindowFactory { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && WindowFactory is { } factory)
            desktop.MainWindow = factory();

        base.OnFrameworkInitializationCompleted();
    }
}
