using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace HunterPie.Linux.Overlay.Views;

/// <summary>Lightweight progress bar: track + fill (+ optional marker line), redrawn only when values change.</summary>
public sealed class RatioBar : Control
{
    public static readonly StyledProperty<double> RatioProperty =
        AvaloniaProperty.Register<RatioBar, double>(nameof(Ratio));

    public static readonly StyledProperty<IBrush?> FillProperty =
        AvaloniaProperty.Register<RatioBar, IBrush?>(nameof(Fill), Brushes.LimeGreen);

    public static readonly StyledProperty<IBrush?> TrackProperty =
        AvaloniaProperty.Register<RatioBar, IBrush?>(nameof(Track), new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0)));

    /// <summary>Position (0..1) of a vertical marker line; values &lt;= 0 hide it.</summary>
    public static readonly StyledProperty<double> MarkerProperty =
        AvaloniaProperty.Register<RatioBar, double>(nameof(Marker));

    public static readonly StyledProperty<double> RadiusProperty =
        AvaloniaProperty.Register<RatioBar, double>(nameof(Radius), 2);

    static RatioBar()
    {
        AffectsRender<RatioBar>(RatioProperty, FillProperty, TrackProperty, MarkerProperty, RadiusProperty);
    }

    public double Ratio { get => GetValue(RatioProperty); set => SetValue(RatioProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public double Marker { get => GetValue(MarkerProperty); set => SetValue(MarkerProperty, value); }
    public double Radius { get => GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }

    private static readonly IPen MarkerPen = new Pen(new SolidColorBrush(Color.FromArgb(0xE0, 0x80, 0xDE, 0xEA)), 2);

    public override void Render(DrawingContext context)
    {
        Rect bounds = new(Bounds.Size);
        double r = Radius;

        if (Track is { } track)
            context.DrawRectangle(track, null, bounds, r, r);

        double ratio = Math.Clamp(double.IsNaN(Ratio) ? 0 : Ratio, 0, 1);
        if (ratio > 0 && Fill is { } fill)
            context.DrawRectangle(fill, null, new Rect(0, 0, bounds.Width * ratio, bounds.Height), r, r);

        if (Marker > 0 && Marker < 1)
        {
            double x = Math.Round(bounds.Width * Marker);
            context.DrawLine(MarkerPen, new Point(x, -1), new Point(x, bounds.Height + 1));
        }
    }
}
