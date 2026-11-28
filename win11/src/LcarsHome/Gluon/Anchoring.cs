using System.Windows;
using System.Windows.Controls;

namespace LcarsHome.Gluon;

/// <summary>WinForms anchoring: moves or stretches a child when its parent changes size.</summary>
internal static class Anchoring
{
    public static void Apply(FrameworkElement child, bool horizontal, double delta)
    {
        if (WideLayout.Busy)
            return;
        var anchor = child switch
        {
            GluonControl g => g.Anchor,
            DisplayTextBox t => t.Anchor,
            MediaHost m => m.Anchor,
            _ => null,
        } ?? "Top,Left";
        bool near = anchor.Contains(horizontal ? "Left" : "Top", StringComparison.Ordinal);
        bool far = anchor.Contains(horizontal ? "Right" : "Bottom", StringComparison.Ordinal);
        var posProp = horizontal ? Canvas.LeftProperty : Canvas.TopProperty;
        var sizeProp = horizontal ? FrameworkElement.WidthProperty : FrameworkElement.HeightProperty;
        double pos = child.GetValue(posProp) is double p && !double.IsNaN(p) ? p : 0;
        double size = (double)child.GetValue(sizeProp);

        if (near && far)
        {
            if (!double.IsNaN(size))
                child.SetValue(sizeProp, Math.Max(0, size + delta));
        }
        else if (far)
            child.SetValue(posProp, pos + delta);
        else if (!near)
            child.SetValue(posProp, pos + delta / 2);
    }
}
