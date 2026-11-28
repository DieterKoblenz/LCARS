namespace LcarsHome.Gluon;

/// <summary>The colour slots of the original Gluon palette, in the original order (Settings.cfg uses these numbers).</summary>
public enum ColorIndex
{
    WindowBackground,
    WindowText,
    ControlNormal,
    ControlNormalText,
    ControlPressed,
    ControlPressedText,
    WarningDark,
    WarningDarkText,
    WarningLight,
    WarningLightText,
    InfoDark,
    InfoDarkText,
    InfoLight,
    InfoLightText,
    ControlColor1,
    ControlColor2,
    ControlColorAffirmative,
    ControlColorNegative,
    ControlDisabled,
    ControlDisabledText,
    ControlColor3,
    ControlColorPascal,
    ControlColorMarlies,
    ControlColor4,
}

/// <summary>The curve images the original painted over control corners (Resources/Curve.png and its flips).</summary>
public enum InterfaceImage
{
    None = 0,
    WindowCurveNormal,
    WindowCurveFlipX,
    WindowCurveFlipY,
    WindowCurveFlipXY,
    WindowCurveInverse,
    WindowCurveInverseFlipX,
    WindowCurveInverseFlipY,
    WindowCurveInverseFlipXY,
}

/// <summary>Same as System.Drawing.ContentAlignment.</summary>
public enum ContentAlignment
{
    TopLeft,
    TopCenter,
    TopRight,
    MiddleLeft,
    MiddleCenter,
    MiddleRight,
    BottomLeft,
    BottomCenter,
    BottomRight,
}

/// <summary>Same as System.Windows.Forms.PictureBoxSizeMode.</summary>
public enum PictureBoxSizeMode
{
    Normal,
    StretchImage,
    AutoSize,
    CenterImage,
    Zoom,
}

public interface IColorable
{
    void SetupColors(ColorPalette c);
}

public interface IVisibleInfo
{
    int TabIndex { get; }
    bool Visible { get; set; }
}

/// <summary>Mouse position relative to the control, like WinForms MouseEventArgs.</summary>
public sealed class GMouseEventArgs(int x, int y) : EventArgs
{
    public int X { get; } = x;
    public int Y { get; } = y;
}

public delegate void VoidEventHandler();
