using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;

namespace LcarsHome.Gluon;

/// <summary>
/// Lays the original 1280-wide screens out for a wider screen. The original designs are fixed
/// (hardly any anchors), so each screen gets a horizontal zone that takes up the extra width:
/// controls left of it stay, controls right of it move along, and controls inside or across it
/// get wider. A zone of zero width works as a cut line. Nested frames and user controls are laid
/// out the same way in their own coordinates. Positions are always computed from the original
/// layout, so resizing back and forth doesn't drift.
/// </summary>
public static class WideLayout
{
    /// <summary>The stretch zone per screen, in original pixels; chosen so lists and bars get longer and pictures don't.</summary>
    private static readonly Dictionary<string, (double x0, double x1)> Zones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["overview"] = (720, 720),
        ["agenda"] = (0, 1100),
        ["agendaday"] = (700, 700),
        ["agendaitem"] = (736, 736),
        ["notes"] = (700, 700),
        ["groceries"] = (790, 1200),
        ["addgroceries"] = (700, 700),
        ["buienradar"] = (282, 282),
        ["treintijden"] = (950, 1250),
        ["traffic"] = (250, 610),
        ["mediaplayer"] = (670, 975),
        ["librarybrowser"] = (100, 1160),
        ["searchlibrary"] = (860, 1000),
        ["playlists"] = (900, 1180),
        ["internet"] = (1186, 1190),
        ["transferobex"] = (290, 1262),
    };

    private static readonly (double, double) DefaultZone = (700, 700);

    private sealed record Original(double Left, double Width);
    private static readonly ConditionalWeakTable<FrameworkElement, Original> originals = new();

    /// <summary>True while laying out, so WinForms anchoring doesn't move things a second time.</summary>
    public static bool Busy { get; private set; }

    public static void Apply(Panel panel, string tag, double extra)
    {
        var (x0, x1) = Zones.TryGetValue(tag, out var z) ? z : DefaultZone;
        double k = x1 > x0 ? (x1 - x0 + extra) / (x1 - x0) : 1;
        double Map(double x) =>
            x <= x0 ? x :
            x >= x1 ? x + extra :
            x0 + (x - x0) * k;

        Busy = true;
        try
        {
            Layout(panel, Map);
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>
    /// For a control that the screen moved itself: its current position becomes its original one
    /// (call while it is at its 1280-wide position, then lay the screen out again).
    /// </summary>
    public static void Forget(FrameworkElement e) => originals.Remove(e);

    private static Original OriginalOf(FrameworkElement e) =>
        originals.GetValue(e, el =>
        {
            double left = Canvas.GetLeft(el);
            return new Original(double.IsNaN(left) ? 0 : left, el.Width);
        });

    private static void Layout(Panel container, Func<double, double> map)
    {
        foreach (var child in container.Children.OfType<FrameworkElement>().ToList())
        {
            var o = OriginalOf(child);
            double left = map(o.Left);
            if (double.IsNaN(o.Width))
            {
                Canvas.SetLeft(child, left);
                continue;
            }
            double right = map(o.Left + o.Width);
            double width = right - left;

            if (child is LcarsHome.Panels.DisplayKeyboard)
            {
                // The on-screen keyboard keeps its keys as they are.
                Canvas.SetLeft(child, left);
                continue;
            }

            if (child is DisplayArrow)
            {
                // Arrows keep their size.
                Canvas.SetLeft(child, left);
                continue;
            }

            if (child is DisplayPictureBox)
            {
                // Pictures keep their size, centred in the space they now have.
                Canvas.SetLeft(child, left + (width - o.Width) / 2);
                continue;
            }

            Canvas.SetLeft(child, left);
            child.Width = Math.Max(0, width);

            // Frames and user controls: the same mapping in their own coordinates.
            if (child is Panel p && p.Children.Count > 0 && width != o.Width)
                Layout(p, x => map(o.Left + x) - left);
            else if (child is Panel p2 && p2.Children.Count > 0)
                Layout(p2, x => x);
        }
    }
}
