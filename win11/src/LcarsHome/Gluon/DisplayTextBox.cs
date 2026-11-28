using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LcarsHome.Gluon;

/// <summary>The original DisplayTextBox: a borderless text box in palette colours.</summary>
public sealed class DisplayTextBox : TextBox, IColorable, IVisibleInfo
{
    public DisplayTextBox()
    {
        BorderThickness = new Thickness(0);
        Padding = new Thickness(0);
        Margin = new Thickness(0);
        FontFamily = new FontFamily("Impact");
        FontSize = 24 * 96.0 / 72.0;
        VerticalContentAlignment = VerticalAlignment.Top;
        FocusVisualStyle = null;
        IsInactiveSelectionHighlightEnabled = true;
        // WinForms text boxes start with the caret at the end without selecting.
        ContextMenu = null;
    }

    public ColorIndex ColorBackground { get; set; } = ColorIndex.WindowBackground;
    public ColorIndex ColorText { get; set; } = ColorIndex.WindowText;
    public string? ClickSound { get; set; }
    public string? Anchor { get; set; }
    public string? FocusControlName { get; set; }

    public string FontName
    {
        get => FontFamily.Source;
        set => FontFamily = new FontFamily(value);
    }

    private double fontPt = 24;
    public double FontPt
    {
        get => fontPt;
        set { fontPt = value; FontSize = value * 96.0 / 72.0; }
    }

    public bool FontBold
    {
        get => FontWeight == FontWeights.Bold;
        set => FontWeight = value ? FontWeights.Bold : FontWeights.Normal;
    }

    public bool Multiline
    {
        get => AcceptsReturn;
        set
        {
            AcceptsReturn = value;
            TextWrapping = value ? TextWrapping.Wrap : TextWrapping.NoWrap;
        }
    }

    public int Left
    {
        get { var v = Canvas.GetLeft(this); return double.IsNaN(v) ? 0 : (int)v; }
        set => Canvas.SetLeft(this, value);
    }

    public int Top
    {
        get { var v = Canvas.GetTop(this); return double.IsNaN(v) ? 0 : (int)v; }
        set => Canvas.SetTop(this, value);
    }

    public bool Visible
    {
        get => Visibility == Visibility.Visible;
        set => Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Show() => Visible = true;
    public void Hide() => Visible = false;

    /// <summary>WinForms SelectionStart.</summary>
    public int SelectionStartWF { get => SelectionStart; set => SelectionStart = value; }

    public void SetupColors(ColorPalette c)
    {
        Background = c.Brush(ColorBackground);
        Foreground = c.Brush(ColorText);
        CaretBrush = c.Brush(ColorText);
        SelectionBrush = c.Brush(ColorText);
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        GluonApp.UserActivity();
        if (!string.IsNullOrEmpty(ClickSound))
            GluonApp.Sounds.Play(ClickSound);
        base.OnPreviewMouseDown(e);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (!string.IsNullOrEmpty(FocusControlName) && FindName(FocusControlName) is UIElement target)
            target.Focus();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        GluonApp.UserActivity();
        base.OnPreviewKeyDown(e);
    }
}
