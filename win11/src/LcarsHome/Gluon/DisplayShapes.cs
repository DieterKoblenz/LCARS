using System.Windows;
using System.Windows.Media;

namespace LcarsHome.Gluon;

/// <summary>Port of DisplayCorner: a solid rounded corner piece in its background colour.</summary>
public sealed class DisplayCorner : GluonControl
{
    public ColorIndex ColorBackground { get; set; } = ColorIndex.WindowBackground;
    public bool FlipX { get; set; }
    public bool FlipY { get; set; }

    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = null;
        ForeBrush = c.Brush(ColorBackground);
    }

    protected override void RenderContent(DrawingContext dc, Size size)
    {
        var g = Curves.Shape(false, FlipX, FlipY);
        dc.PushTransform(new ScaleTransform(size.Width, size.Height));
        dc.DrawGeometry(ForeBrush, null, g);
        dc.Pop();
    }

    protected override void OnRender(DrawingContext dc) => RenderContent(dc, new Size(ActualWidth, ActualHeight));
}

/// <summary>Port of DisplayArrow: a triangle pointing up (0), right (1), down (2) or left (3).</summary>
public sealed class DisplayArrow : GluonControl
{
    public ColorIndex ArrowColor { get; set; } = ColorIndex.ControlColor1;
    public int Direction { get; set; }

    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = null;
        ForeBrush = c.Brush(ArrowColor);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        Point[] p = Direction switch
        {
            1 => [new(0, h), new(0, 0), new(w, h / 2)],
            2 => [new(0, 0), new(w, 0), new(w / 2, h)],
            3 => [new(w, h), new(w, 0), new(0, h / 2)],
            _ => [new(0, h), new(w, h), new(w / 2, 0)],
        };
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(p[0], true, true);
            ctx.LineTo(p[1], false, false);
            ctx.LineTo(p[2], false, false);
        }
        dc.DrawGeometry(ForeBrush, null, g);
    }
}

/// <summary>Port of DisplayPictureBox / PictureBox.</summary>
public sealed class DisplayPictureBox : GluonControl
{
    private ImageSource? image;

    public PictureBoxSizeMode SizeMode { get; set; }

    public ImageSource? Image
    {
        get => image;
        set { image = value; InvalidateVisual(); }
    }

    protected override void ApplyColors(ColorPalette c)
    {
        BackBrush = null;
        ForeBrush = null;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (image == null)
            return;
        double w = ActualWidth, h = ActualHeight, iw = image.Width, ih = image.Height;
        Rect r = SizeMode switch
        {
            PictureBoxSizeMode.StretchImage => new Rect(0, 0, w, h),
            PictureBoxSizeMode.CenterImage => new Rect((w - iw) / 2, (h - ih) / 2, iw, ih),
            PictureBoxSizeMode.Zoom => Zoom(w, h, iw, ih),
            _ => new Rect(0, 0, iw, ih),
        };
        dc.DrawImage(image, r);
    }

    private static Rect Zoom(double w, double h, double iw, double ih)
    {
        double s = Math.Min(w / iw, h / ih);
        return new Rect((w - iw * s) / 2, (h - ih * s) / 2, iw * s, ih * s);
    }
}
