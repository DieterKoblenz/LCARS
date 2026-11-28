using System.Windows.Input;
using System.Windows.Media;

namespace LcarsHome.Gluon;

/// <summary>Port of Gluon's DisplayButton: a coloured block with text that flashes, beeps and lights up when pressed.</summary>
public class DisplayButton : GluonControl
{
    private readonly GTimer releaseTimer = new(100);
    private bool isMouseDown;
    private bool flashWarning;
    private bool flashInfo;
    private bool enabled = true;

    public ColorIndex ColorNormal { get; set; } = ColorIndex.ControlNormal;
    public ColorIndex ColorText { get; set; } = ColorIndex.ControlNormalText;
    public bool Clickable { get; set; } = true;
    public string? ClickSound { get; set; } = "207";
    public bool InverseFlash { get; set; }

    public bool Enabled
    {
        get => enabled;
        set => enabled = value;
    }

    public bool IsWarningFlashing => flashWarning;
    public bool IsInfoFlashing => flashInfo;

    public DisplayButton()
    {
        ScaleFixedWidth = true;
        releaseTimer.Tick += (_, _) =>
        {
            releaseTimer.Stop();
            if (enabled && Clickable && !isMouseDown)
                Refresh();
        };
    }

    protected override void ApplyColors(ColorPalette c)
    {
        if (!enabled)
        {
            BackBrush = c.Brush(ColorIndex.ControlDisabled);
            ForeBrush = c.Brush(ColorIndex.ControlDisabledText);
        }
        else if (!flashWarning && flashInfo)
        {
            bool light = GluonApp.InfoFlashState ^ InverseFlash;
            BackBrush = c.Brush(light ? ColorIndex.InfoLight : ColorIndex.InfoDark);
            ForeBrush = c.Brush(light ? ColorIndex.InfoLightText : ColorIndex.InfoDarkText);
        }
        else if (flashWarning)
        {
            bool light = GluonApp.WarningFlashState ^ InverseFlash;
            BackBrush = c.Brush(light ? ColorIndex.WarningLight : ColorIndex.WarningDark);
            ForeBrush = c.Brush(light ? ColorIndex.WarningLightText : ColorIndex.WarningDarkText);
        }
        else
        {
            BackBrush = c.Brush(ColorNormal);
            ForeBrush = c.Brush(ColorText);
        }
    }

    /// <summary>Re-applies the colours for the current state (SetupColorsLocal in the original).</summary>
    protected void Refresh()
    {
        ApplyColors(GluonApp.Colors);
        InvalidateVisual();
    }

    public void StartWarningFlash()
    {
        if (flashWarning)
            return;
        flashWarning = true;
        GluonApp.FlashWarning += OnFlash;
        Refresh();
    }

    public void StopWarningFlash()
    {
        if (!flashWarning)
            return;
        flashWarning = false;
        GluonApp.FlashWarning -= OnFlash;
        Refresh();
    }

    public void StartInfoFlash()
    {
        if (flashInfo)
            return;
        flashInfo = true;
        GluonApp.FlashInfo += OnFlash;
        Refresh();
    }

    public void StopInfoFlash()
    {
        if (!flashInfo)
            return;
        flashInfo = false;
        GluonApp.FlashInfo -= OnFlash;
        Refresh();
    }

    private void OnFlash()
    {
        if (!isMouseDown && !releaseTimer.Enabled)
            Refresh();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        e.Handled = true;
        GluonApp.UserActivity();
        if (!enabled)
            return;
        if (Clickable)
        {
            isMouseDown = true;
            GluonApp.Sounds.Play(ClickSound);
            BackBrush = GluonApp.Colors.Brush(ColorIndex.ControlPressed);
            ForeBrush = GluonApp.Colors.Brush(ColorIndex.ControlPressedText);
            InvalidateVisual();
            releaseTimer.Stop();
            releaseTimer.Start();
        }
        CaptureMouse();
        RaiseMouseDown(e);
        // As in WinForms: click, double click, click.
        if (e.ClickCount == 2)
            RaiseDoubleClick();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        e.Handled = true;
        bool inside = IsInside(e);
        bool wasCaptured = IsMouseCaptured;
        ReleaseMouseCapture();
        GluonApp.UserActivity();
        if (!enabled)
            return;
        if (Clickable)
        {
            isMouseDown = false;
            if (!releaseTimer.Enabled)
                Refresh();
        }
        RaiseMouseUp(e);
        if (inside && wasCaptured)
            RaiseClick();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (Clickable && !IsMouseCaptured)
        {
            isMouseDown = false;
            releaseTimer.Stop();
            Refresh();
        }
    }
}

/// <summary>Port of DisplayProgressBar: a button whose left part is filled with the text colour.</summary>
public sealed class DisplayProgressBar : DisplayButton
{
    public double MinValue { get; set; }
    public double MaxValue { get; set; }
    private double value;

    public double Value
    {
        get => value;
        set { this.value = value; InvalidateVisual(); }
    }

    protected override void RenderContent(DrawingContext dc, System.Windows.Size size)
    {
        double u = MaxValue - MinValue == 0 ? 0 : (value - MinValue) / (MaxValue - MinValue);
        dc.DrawRectangle(ForeBrush, null, new System.Windows.Rect(0, 0, size.Width * Math.Clamp(u, 0, 1), size.Height));
    }
}
