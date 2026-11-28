using System.Windows;
using System.Windows.Media;

namespace LcarsHome.Controls;

/// <summary>
/// The LCARS "elbow": a vertical sidebar block that curves into a horizontal bar.
/// Drawn at the top (bar along the top edge) or bottom (bar along the bottom edge).
/// </summary>
public sealed class Elbow : FrameworkElement
{
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(Elbow), new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SidebarWidthProperty = DependencyProperty.Register(
        nameof(SidebarWidth), typeof(double), typeof(Elbow), new FrameworkPropertyMetadata(200.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty BarHeightProperty = DependencyProperty.Register(
        nameof(BarHeight), typeof(double), typeof(Elbow), new FrameworkPropertyMetadata(28.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty OuterRadiusProperty = DependencyProperty.Register(
        nameof(OuterRadius), typeof(double), typeof(Elbow), new FrameworkPropertyMetadata(70.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty InnerRadiusProperty = DependencyProperty.Register(
        nameof(InnerRadius), typeof(double), typeof(Elbow), new FrameworkPropertyMetadata(30.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty IsBottomProperty = DependencyProperty.Register(
        nameof(IsBottom), typeof(bool), typeof(Elbow), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public double SidebarWidth { get => (double)GetValue(SidebarWidthProperty); set => SetValue(SidebarWidthProperty, value); }
    public double BarHeight { get => (double)GetValue(BarHeightProperty); set => SetValue(BarHeightProperty, value); }
    public double OuterRadius { get => (double)GetValue(OuterRadiusProperty); set => SetValue(OuterRadiusProperty, value); }
    public double InnerRadius { get => (double)GetValue(InnerRadiusProperty); set => SetValue(InnerRadiusProperty, value); }
    public bool IsBottom { get => (bool)GetValue(IsBottomProperty); set => SetValue(IsBottomProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        double s = Math.Min(SidebarWidth, w), b = Math.Min(BarHeight, h);
        double R = Math.Min(OuterRadius, Math.Min(s, h));
        double r = Math.Max(0, Math.Min(InnerRadius, Math.Min(w - s, h - b)));
        if (w <= 0 || h <= 0)
            return;

        bool flip = IsBottom;
        Point P(double x, double y) => new(x, flip ? h - y : y);
        var outerSweep = flip ? SweepDirection.Counterclockwise : SweepDirection.Clockwise;
        var innerSweep = flip ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;

        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(P(R, 0), true, true);
            ctx.LineTo(P(w, 0), true, false);
            ctx.LineTo(P(w, b), true, false);
            ctx.LineTo(P(s + r, b), true, false);
            if (r > 0)
                ctx.ArcTo(P(s, b + r), new Size(r, r), 0, false, innerSweep, true, false);
            ctx.LineTo(P(s, h), true, false);
            ctx.LineTo(P(0, h), true, false);
            ctx.LineTo(P(0, R), true, false);
            if (R > 0)
                ctx.ArcTo(P(R, 0), new Size(R, R), 0, false, outerSweep, true, false);
        }
        g.Freeze();
        dc.DrawGeometry(Fill, null, g);
    }
}
