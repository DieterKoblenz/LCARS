using System.Windows;
using System.Windows.Controls;

namespace LcarsHome.Gluon;

/// <summary>
/// A full-screen panel (the original DisplayPanel). When shown, every visible control with a
/// TabIndex above 0 is hidden and then revealed in TabIndex order, one group every 10 ms:
/// the original "build-up" animation.
/// </summary>
public class DisplayPanel : GluonControl
{
    private readonly List<UIElement> showControls = new();
    private readonly GTimer showTimer;

    public DisplayPanel()
    {
        showTimer = new GTimer(10);
        showTimer.Tick += ShowTimer_Tick;
        Visibility = Visibility.Collapsed;
    }

    public string? AnimationEndSound { get; set; }

    /// <summary>The panel tag used by ShowTaggedPanel ("overview", "agenda"...).</summary>
    public string PanelTag => Tag?.ToString() ?? "";

    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = c.Brush(ColorIndex.WindowBackground);
        ForeBrush = c.Brush(ColorIndex.WindowText);
    }

    public virtual void OnShow()
    {
        showControls.Clear();
        ListShowControls(this);
        // Sorted from high to low; ShowNextControl takes from the end.
        showControls.Sort((x, y) => TabIndexOf(y).CompareTo(TabIndexOf(x)));
        showTimer.Start();
    }

    public virtual void OnHide()
    {
        while (ShowNextControl())
        {
        }
        showTimer.Stop();
    }

    protected virtual void OnShowFinished()
    {
    }

    private static int TabIndexOf(UIElement e) => e is IVisibleInfo v ? v.TabIndex : 0;

    private void ListShowControls(Panel basec)
    {
        foreach (UIElement c in basec.Children)
        {
            if (c is IVisibleInfo ci && ci.TabIndex > 0 && ci.Visible)
            {
                ci.Visible = false;
                showControls.Add(c);
            }
            if (c is Panel p)
                ListShowControls(p);
        }
    }

    private bool ShowNextControl()
    {
        if (showControls.Count == 0)
            return false;
        int tabindex = TabIndexOf(showControls[^1]);
        while (showControls.Count > 0 && TabIndexOf(showControls[^1]) == tabindex)
        {
            ((IVisibleInfo)showControls[^1]).Visible = true;
            showControls.RemoveAt(showControls.Count - 1);
        }
        return showControls.Count > 0;
    }

    private void ShowTimer_Tick(object? sender, EventArgs e)
    {
        if (!ShowNextControl())
        {
            showTimer.Stop();
            if (!string.IsNullOrEmpty(AnimationEndSound))
                GluonApp.Sounds.Play(AnimationEndSound);
            OnShowFinished();
        }
    }
}

/// <summary>A user control that holds display controls (AgendaDayDisplay, DisplayKeyboard).</summary>
public class DisplayUserControl : GluonControl
{
    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = null;
        ForeBrush = c.Brush(ColorIndex.WindowText);
    }
}
