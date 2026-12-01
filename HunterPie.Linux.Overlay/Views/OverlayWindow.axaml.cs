using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using HunterPie.Linux.Overlay.Platform;
using HunterPie.Linux.Overlay.Services;
using HunterPie.Linux.Overlay.ViewModels;

namespace HunterPie.Linux.Overlay.Views;

public partial class OverlayWindow : Window
{
    private readonly OverlayViewModel? _vm;
    private readonly IOverlayFeed? _feed;
    private readonly DispatcherTimer? _timer;
    private readonly bool _isPreview;

    // Needed by the XAML loader / previewer
    public OverlayWindow() => InitializeComponent();

    public OverlayWindow(OverlayViewModel vm, IOverlayFeed feed, Func<bool>? shouldClose = null, bool backdrop = false)
    {
        InitializeComponent();
        _vm = vm;
        _feed = feed;
        DataContext = vm;
        Opacity = vm.Config.Opacity;
        _isPreview = backdrop;

        if (backdrop)
        {
            // Snapshot/preview mode: fake game-ish background so the widgets are readable in screenshots
            Backdrop.IsVisible = true;
            Backdrop.Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#5A6B4E"), 0),
                    new GradientStop(Color.Parse("#8C7A5B"), 0.5),
                    new GradientStop(Color.Parse("#3D4A57"), 1)
                }
            };
        }

        Tick();
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(Math.Max(16, vm.Config.RefreshMs)), DispatcherPriority.Background, (_, _) =>
        {
            if (shouldClose?.Invoke() == true)
            {
                Close();
                return;
            }

            Tick();
        });
        _timer.Start();

        Root.SizeChanged += (_, _) => Layout();
        Opened += OnOpened;
    }

    public void Tick()
    {
        if (_vm is null || _feed is null)
            return;

        _vm.Update(_feed.Read());
        Root.IsVisible = _vm.IsVisible;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        // Cover the whole screen the window is on
        if (!_isPreview && (Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } screen)
        {
            Position = screen.Bounds.Position;
            Width = screen.Bounds.Width / screen.Scaling;
            Height = screen.Bounds.Height / screen.Scaling;
        }

        if (!_isPreview && OperatingSystem.IsLinux())
        {
            string? error = X11Overlay.Apply(this, clickThrough: true);
            if (error is not null)
                Console.Error.WriteLine($"[overlay] X11 setup: {error}");
        }

        Layout();
    }

    /// <summary>Positions widgets from the config's screen fractions.</summary>
    public void Layout()
    {
        if (_vm is null)
            return;

        double w = Root.Bounds.Width > 0 ? Root.Bounds.Width : Width;
        double h = Root.Bounds.Height > 0 ? Root.Bounds.Height : Height;

        Backdrop.Width = w;
        Backdrop.Height = h;

        Place(MonstersHost, _vm.Config.Monsters.Position, w, h);
        Place(DamageHost, _vm.Config.DamageMeter.Position, w, h);
    }

    private static void Place(LayoutTransformControl host, WidgetPosition pos, double w, double h)
    {
        Canvas.SetLeft(host, pos.X * w);
        Canvas.SetTop(host, pos.Y * h);
        host.LayoutTransform = Math.Abs(pos.Scale - 1) > 0.001 ? new ScaleTransform(pos.Scale, pos.Scale) : null;
    }
}
