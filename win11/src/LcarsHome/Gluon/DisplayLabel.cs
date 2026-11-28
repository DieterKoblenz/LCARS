using System.Windows;
using System.Windows.Input;

namespace LcarsHome.Gluon;

/// <summary>Port of DisplayLabel: text on a palette background, optionally growing to fit its text.</summary>
public sealed class DisplayLabel : GluonControl
{
    private bool autoSizeHeight;
    private int maxHeight;

    public ColorIndex ColorBackground { get; set; } = ColorIndex.WindowBackground;
    public ColorIndex ColorText { get; set; } = ColorIndex.WindowText;
    public string? ClickSound { get; set; }
    public bool AutoSize { get; set; }

    public bool AutoSizeHeight
    {
        get => autoSizeHeight;
        set { autoSizeHeight = value; ApplyHeightForText(); }
    }

    public int MaximumHeight
    {
        get => maxHeight;
        set { maxHeight = value; ApplyHeightForText(); }
    }

    public DisplayLabel()
    {
        SizeChanged += (_, e) => { if (e.WidthChanged) ApplyHeightForText(); };
    }

    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = c.Brush(ColorBackground);
        ForeBrush = c.Brush(ColorText);
    }

    public int GetHeightForText()
    {
        var w = (double.IsNaN(Width) ? ActualWidth : Width) - TextPadding.Left - TextPadding.Right - 2 * GdiPadding;
        var ft = MakeText(DisplayText.Length == 0 ? " " : DisplayText, System.Windows.Media.Brushes.Black, w);
        int h = (int)Math.Ceiling(ft.Height + TextPadding.Top + TextPadding.Bottom);
        return maxHeight > 0 ? Math.Min(h, maxHeight) : h;
    }

    private void ApplyHeightForText()
    {
        if (autoSizeHeight)
            Height = GetHeightForText();
    }

    protected override void OnTextChanged()
    {
        if (AutoSize)
        {
            var ft = MakeText(DisplayText.Length == 0 ? " " : DisplayText, System.Windows.Media.Brushes.Black, 100000);
            Width = Math.Ceiling(ft.WidthIncludingTrailingWhitespace + 2 * GdiPadding + TextPadding.Left + TextPadding.Right);
            Height = Math.Ceiling(ft.Height + TextPadding.Top + TextPadding.Bottom);
        }
        ApplyHeightForText();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        GluonApp.UserActivity();
        GluonApp.Sounds.Play(ClickSound);
        RaiseMouseDown(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        RaiseMouseUp(e);
        FocusTarget();
        RaiseClick();
    }
}

/// <summary>Port of DisplayBar: a plain coloured block with optional corner curves.</summary>
public sealed class DisplayBar : GluonControl
{
    public ColorIndex ColorNormal { get; set; } = ColorIndex.ControlNormal;
    public string? ClickSound { get; set; }

    /// <summary>The original swallowed mouse clicks on bars unless this was turned off.</summary>
    public bool BlockMouseInput { get; set; } = true;

    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = c.Brush(ColorNormal);
        ForeBrush = c.Brush(ColorIndex.ControlNormalText);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        e.Handled = true;
        GluonApp.UserActivity();
        if (BlockMouseInput)
            return;
        GluonApp.Sounds.Play(ClickSound);
        RaiseMouseDown(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        e.Handled = true;
        if (BlockMouseInput)
            return;
        RaiseMouseUp(e);
        FocusTarget();
        RaiseClick();
    }
}

/// <summary>Port of DisplayFrame: a container on the window background (also used for plain WinForms panels).</summary>
public sealed class DisplayFrame : GluonControl
{
    public ColorIndex ColorBackground { get; set; } = ColorIndex.WindowBackground;

    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = c.Brush(ColorBackground);
        ForeBrush = c.Brush(ColorIndex.WindowText);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        GluonApp.UserActivity();
    }
}
