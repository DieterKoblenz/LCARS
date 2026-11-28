using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LcarsHome.Gluon;

/// <summary>
/// Base for the ported Gluon display controls. It is a Canvas (so frames and bars can hold
/// children at absolute positions, like WinForms) that paints its own background, the
/// original corner curves and a WinForms-Label-style text, and exposes the WinForms
/// properties the original panel code uses (Left, Top, Visible, Text, Show, Hide...).
/// </summary>
public abstract class GluonControl : Canvas, IColorable, IVisibleInfo
{
    private string text = "";
    private Typeface? typeface;

    protected Brush? BackBrush;
    protected Brush? ForeBrush;

    protected GluonControl()
    {
        ClipToBounds = true;
        Focusable = false;
        SnapsToDevicePixels = true;
    }

    // ---- WinForms-like geometry and visibility ----------------------------

    public int Left
    {
        get { var v = GetLeft(this); return double.IsNaN(v) ? 0 : (int)v; }
        set => SetLeft(this, value);
    }

    public int Top
    {
        get { var v = GetTop(this); return double.IsNaN(v) ? 0 : (int)v; }
        set => SetTop(this, value);
    }

    public int W { get => (int)(double.IsNaN(Width) ? ActualWidth : Width); set => Width = value; }
    public int H { get => (int)(double.IsNaN(Height) ? ActualHeight : Height); set => Height = value; }
    public int Right => Left + W;
    public int Bottom => Top + H;

    public int TabIndex { get; set; }

    public bool Visible
    {
        get => Visibility == Visibility.Visible;
        set => Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Show() => Visible = true;
    public void Hide() => Visible = false;
    public void BringToFront() => SetZIndex(this, 1000);

    /// <summary>Top,Bottom,Left,Right anchors from the designer, applied when the parent is resized.</summary>
    public string? Anchor { get; set; }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if ((e.Property == WidthProperty || e.Property == HeightProperty) &&
            e.OldValue is double o && e.NewValue is double n && !double.IsNaN(o) && !double.IsNaN(n) && o != n)
        {
            bool horizontal = e.Property == WidthProperty;
            foreach (var child in Children)
                if (child is FrameworkElement fe)
                    Anchoring.Apply(fe, horizontal, n - o);
        }
    }

    // ---- text ----------------------------------------------------------------

    public string Text
    {
        get => text;
        set
        {
            value ??= "";
            if (value == text)
                return;
            text = value;
            OnTextChanged();
            InvalidateVisual();
        }
    }

    public string FontName { get; set; } = "Impact";
    public double FontPt { get; set; } = 24;
    public bool FontBold { get; set; }
    public ContentAlignment TextAlign { get; set; } = ContentAlignment.TopLeft;
    public Thickness TextPadding { get; set; }
    public bool AutoEllipsis { get; set; }
    public bool UseMnemonic { get; set; } = true;

    /// <summary>The WinForms Margin (kept separate from WPF's Margin, which would move the control).</summary>
    public Thickness MarginWF { get; set; } = new(3);

    /// <summary>Font size in WPF units (WinForms sizes are in points).</summary>
    public double EmSize => FontPt * 96.0 / 72.0;

    protected Typeface Typeface => typeface ??= new Typeface(
        new FontFamily(FontName), FontStyles.Normal, FontBold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);

    protected virtual void OnTextChanged()
    {
    }

    /// <summary>Text as a WinForms Label shows it (a single &amp; marks a mnemonic and is hidden).</summary>
    protected string DisplayText => UseMnemonic ? StripMnemonic(text) : text;

    private static string StripMnemonic(string s)
    {
        if (s.IndexOf('&') < 0)
            return s;
        var sb = new System.Text.StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '&')
            {
                if (i + 1 < s.Length && s[i + 1] == '&')
                {
                    sb.Append('&');
                    i++;
                }
                continue;
            }
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    /// <summary>GDI's TextRenderer leaves about 1/6 em free on both sides of label text.</summary>
    protected double GdiPadding => EmSize / 6.0;

    /// <summary>The width an AutoSize WinForms control would take for this text.</summary>
    public int PreferredWidth(string s)
    {
        var ft = new FormattedText(StripMnemonic(s ?? ""), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface, EmSize,
            Brushes.Black, 1.0);
        return (int)Math.Ceiling(ft.WidthIncludingTrailingWhitespace + 2 * GdiPadding + TextPadding.Left + TextPadding.Right);
    }

    protected FormattedText MakeText(string s, Brush brush, double maxWidth)
    {
        var ft = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface, EmSize, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        ft.MaxTextWidth = Math.Max(1, maxWidth);
        ft.Trimming = AutoEllipsis ? TextTrimming.CharacterEllipsis : TextTrimming.None;
        return ft;
    }

    protected void DrawLabelText(DrawingContext dc, Rect area)
    {
        var s = DisplayText;
        if (s.Length == 0 || ForeBrush == null)
            return;
        var pad = TextPadding;
        double x = area.X + pad.Left + GdiPadding;
        double w = area.Width - pad.Left - pad.Right - 2 * GdiPadding;
        double y = area.Y + pad.Top;
        double h = area.Height - pad.Top - pad.Bottom;
        var ft = MakeText(s, ForeBrush, w);
        ft.TextAlignment = TextAlign switch
        {
            ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => TextAlignment.Center,
            ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => TextAlignment.Right,
            _ => TextAlignment.Left,
        };
        double ty = TextAlign switch
        {
            ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => y + (h - ft.Height) / 2,
            ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight => y + h - ft.Height,
            _ => y,
        };
        dc.PushClip(new RectangleGeometry(area));
        dc.DrawText(ft, new Point(x, Math.Round(ty)));
        dc.Pop();
    }

    // ---- corner curves -----------------------------------------------------

    public InterfaceImage ImageLeftTop { get; set; }
    public InterfaceImage ImageRightTop { get; set; }
    public InterfaceImage ImageRightBottom { get; set; }
    public InterfaceImage ImageLeftBottom { get; set; }
    public double ScaleLeftTop { get; set; } = 0.25;
    public double ScaleRightTop { get; set; } = 0.25;
    public double ScaleRightBottom { get; set; } = 0.25;
    public double ScaleLeftBottom { get; set; } = 0.25;
    public bool ScaleFixedWidth { get; set; }

    protected void DrawCorners(DrawingContext dc, Size size)
    {
        double w = size.Width, h = size.Height;
        double baseW = ScaleFixedWidth ? h : w;
        var bg = GluonApp.Colors.Brush(ColorIndex.WindowBackground);
        if (ImageLeftTop != InterfaceImage.None)
            Curves.Draw(dc, ImageLeftTop, new Rect(0, 0, (int)(baseW * ScaleLeftTop), (int)(h * ScaleLeftTop)), bg);
        if (ImageRightTop != InterfaceImage.None)
        {
            int cw = (int)(baseW * ScaleRightTop);
            Curves.Draw(dc, ImageRightTop, new Rect(w - cw, 0, cw, (int)(h * ScaleRightTop)), bg);
        }
        if (ImageRightBottom != InterfaceImage.None)
        {
            int cw = (int)(baseW * ScaleRightBottom), ch = (int)(h * ScaleRightBottom);
            Curves.Draw(dc, ImageRightBottom, new Rect(w - cw, h - ch, cw, ch), bg);
        }
        if (ImageLeftBottom != InterfaceImage.None)
        {
            int ch = (int)(h * ScaleLeftBottom);
            Curves.Draw(dc, ImageLeftBottom, new Rect(0, h - ch, (int)(baseW * ScaleLeftBottom), ch), bg);
        }
    }

    // ---- colours -------------------------------------------------------------

    /// <summary>Picks BackBrush/ForeBrush from the palette for the control's current state.</summary>
    protected abstract void ApplyColors(ColorPalette c);

    public virtual void SetupColors(ColorPalette c)
    {
        ApplyColors(c);
        InvalidateVisual();
        foreach (var child in Children)
            if (child is IColorable col)
                col.SetupColors(c);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size = new Size(ActualWidth, ActualHeight);
        if (BackBrush != null)
            dc.DrawRectangle(BackBrush, null, new Rect(size));
        RenderContent(dc, size);
        DrawCorners(dc, size);
        DrawLabelText(dc, new Rect(size));
    }

    protected virtual void RenderContent(DrawingContext dc, Size size)
    {
    }

    // ---- mouse helpers -----------------------------------------------------

    public event EventHandler? Click;
    public event EventHandler? DoubleClick;
    public event EventHandler<GMouseEventArgs>? GMouseDown;
    public event EventHandler<GMouseEventArgs>? GMouseUp;
    public event EventHandler<GMouseEventArgs>? GMouseMove;

    protected GMouseEventArgs MouseArgs(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        return new GMouseEventArgs((int)p.X, (int)p.Y);
    }

    protected void RaiseClick() => Click?.Invoke(this, EventArgs.Empty);
    protected void RaiseDoubleClick() => DoubleClick?.Invoke(this, EventArgs.Empty);
    protected void RaiseMouseDown(MouseEventArgs e) => GMouseDown?.Invoke(this, MouseArgs(e));
    protected void RaiseMouseUp(MouseEventArgs e) => GMouseUp?.Invoke(this, MouseArgs(e));

    protected bool IsInside(MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        return p.X >= 0 && p.Y >= 0 && p.X < ActualWidth && p.Y < ActualHeight;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        GMouseMove?.Invoke(this, MouseArgs(e));
    }

    /// <summary>Name of a text box to focus when clicked (the original's FocusControl).</summary>
    public string? FocusControlName { get; set; }

    protected void FocusTarget()
    {
        if (string.IsNullOrEmpty(FocusControlName))
            return;
        if (FindName(FocusControlName) is UIElement target)
            target.Focus();
    }
}
