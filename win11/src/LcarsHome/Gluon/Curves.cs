using System.Windows;
using System.Windows.Media;

namespace LcarsHome.Gluon;

/// <summary>
/// Draws the original corner curves. Resources/Curve.png is a quarter circle: the "normal" image covers
/// the area outside a quarter ellipse centred on the rectangle's bottom-right corner (rounding a
/// top-left corner), the "inverse" image covers the quarter ellipse itself (an inner elbow curve).
/// Both are painted in the window background colour, then flipped as named.
/// </summary>
public static class Curves
{
    public static void Draw(DrawingContext dc, InterfaceImage image, Rect r, Brush brush)
    {
        if (r.Width <= 0 || r.Height <= 0 || image == InterfaceImage.None)
            return;
        bool inverse = image >= InterfaceImage.WindowCurveInverse;
        bool flipX = image is InterfaceImage.WindowCurveFlipX or InterfaceImage.WindowCurveFlipXY
            or InterfaceImage.WindowCurveInverseFlipX or InterfaceImage.WindowCurveInverseFlipXY;
        bool flipY = image is InterfaceImage.WindowCurveFlipY or InterfaceImage.WindowCurveFlipXY
            or InterfaceImage.WindowCurveInverseFlipY or InterfaceImage.WindowCurveInverseFlipXY;

        var g = Shape(inverse, flipX, flipY);
        var m = Matrix.Identity;
        m.Scale(r.Width, r.Height);
        m.Translate(r.X, r.Y);
        dc.PushTransform(new MatrixTransform(m));
        dc.DrawGeometry(brush, null, g);
        dc.Pop();
    }

    /// <summary>The shape in a unit square.</summary>
    public static Geometry Shape(bool inverse, bool flipX, bool flipY)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            if (inverse)
            {
                ctx.BeginFigure(new Point(1, 1), true, true);
                ctx.LineTo(new Point(1, 0), false, false);
            }
            else
            {
                ctx.BeginFigure(new Point(0, 0), true, true);
                ctx.LineTo(new Point(1, 0), false, false);
            }
            ctx.ArcTo(new Point(0, 1), new Size(1, 1), 0, false, SweepDirection.Counterclockwise, false, false);
        }
        if (flipX || flipY)
            g.Transform = new ScaleTransform(flipX ? -1 : 1, flipY ? -1 : 1, 0.5, 0.5);
        g.Freeze();
        return g;
    }
}
