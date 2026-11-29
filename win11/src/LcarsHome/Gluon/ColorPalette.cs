using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace LcarsHome.Gluon;

/// <summary>
/// The colour palette, ported from Gluon's ColorPalette. Colours come from the original's
/// Settings.cfg format (<c>colors { N = argb; }</c>) when present; otherwise from the defaults,
/// which are the colours of the Settings.cfg the original installation ran with.
/// The dark scheme is used by the screensaver.
/// </summary>
public sealed partial class ColorPalette
{
    private const float DarkMultiplier = 0.4f;

    private readonly Color[] normal;
    private readonly Color[] dark;
    private readonly SolidColorBrush[] normalBrushes;
    private readonly SolidColorBrush[] darkBrushes;

    public bool InDarkMode { get; private set; }

    public static readonly IReadOnlyDictionary<ColorIndex, Color> Defaults = new Dictionary<ColorIndex, Color>
    {
        [ColorIndex.WindowBackground] = Rgb(0x000000),
        [ColorIndex.WindowText] = Rgb(0xFF8000),
        [ColorIndex.ControlNormal] = Rgb(0x2350B5),
        [ColorIndex.ControlNormalText] = Rgb(0x000000),
        [ColorIndex.ControlPressed] = Rgb(0x97C3E1),
        [ColorIndex.ControlPressedText] = Rgb(0x000000),
        [ColorIndex.WarningDark] = Rgb(0x660000),
        [ColorIndex.WarningDarkText] = Rgb(0x000000),
        [ColorIndex.WarningLight] = Rgb(0xFF0000),
        [ColorIndex.WarningLightText] = Rgb(0x000000),
        [ColorIndex.InfoDark] = Rgb(0x133D87),
        [ColorIndex.InfoDarkText] = Rgb(0x000000),
        [ColorIndex.InfoLight] = Rgb(0x335DA7),
        [ColorIndex.InfoLightText] = Rgb(0x000000),
        [ColorIndex.ControlColor1] = Rgb(0xD45F10),
        [ColorIndex.ControlColor2] = Rgb(0xFF8000),
        [ColorIndex.ControlColorAffirmative] = Rgb(0x008000),
        [ColorIndex.ControlColorNegative] = Rgb(0xFF0000),
        [ColorIndex.ControlDisabled] = Rgb(0x4D4D4D),
        [ColorIndex.ControlDisabledText] = Rgb(0xC0C0C0),
        [ColorIndex.ControlColor3] = Rgb(0xA89B71),
        [ColorIndex.ControlColorPascal] = Rgb(0xFFFFFF),
        [ColorIndex.ControlColorMarlies] = Rgb(0x0080FF),
        [ColorIndex.ControlColor4] = Rgb(0x46616E),
    };

    public ColorPalette(IReadOnlyDictionary<int, Color>? overrides = null)
    {
        int n = Enum.GetValues<ColorIndex>().Length;
        normal = new Color[n];
        dark = new Color[n];
        for (int i = 0; i < n; i++)
        {
            normal[i] = overrides != null && overrides.TryGetValue(i, out var c) ? c : Defaults[(ColorIndex)i];
            dark[i] = IsWarning((ColorIndex)i) ? normal[i] : Darken(normal[i]);
        }
        normalBrushes = normal.Select(Freeze).ToArray();
        darkBrushes = dark.Select(Freeze).ToArray();
    }

    public Color this[ColorIndex index] => InDarkMode ? dark[(int)index] : normal[(int)index];

    /// <summary>The colour of the normal (not dark) scheme.</summary>
    public Color Normal(ColorIndex index) => normal[(int)index];

    public SolidColorBrush Brush(ColorIndex index) => InDarkMode ? darkBrushes[(int)index] : normalBrushes[(int)index];

    public void SetupNormalScheme() => InDarkMode = false;
    public void SetupDarkScheme() => InDarkMode = true;

    /// <summary>Reads <c>colors.N = value;</c> lines from an original Gluon Settings.cfg.</summary>
    public static ColorPalette Load(IEnumerable<string> settingsFiles)
    {
        var overrides = new Dictionary<int, Color>();
        foreach (var file in settingsFiles)
        {
            if (!File.Exists(file))
                continue;
            var text = File.ReadAllText(file);
            // Gluon's Configuration class stores "colors.N" as a nested structure: colors { N = argb; }
            foreach (Match block in ColorBlock().Matches(text))
                foreach (Match m in Entry().Matches(block.Groups[1].Value))
                    overrides[int.Parse(m.Groups[1].Value)] = FromArgb(m.Groups[2].Value);
            foreach (Match m in ColorSetting().Matches(text))
                overrides[int.Parse(m.Groups[1].Value)] = FromArgb(m.Groups[2].Value);
        }
        return new ColorPalette(overrides);
    }

    [GeneratedRegex(@"colors\.(\d+)\s*=\s*(-?\d+)\s*;")]
    private static partial Regex ColorSetting();

    [GeneratedRegex(@"\bcolors\s*\{([^}]*)\}")]
    private static partial Regex ColorBlock();

    [GeneratedRegex(@"(\d+)\s*=\s*(-?\d+)\s*;")]
    private static partial Regex Entry();

    private static Color FromArgb(string value)
    {
        int argb = unchecked((int)long.Parse(value));
        return Color.FromRgb((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
    }

    private static bool IsWarning(ColorIndex i) =>
        i is ColorIndex.WarningLight or ColorIndex.WarningLightText or ColorIndex.WarningDark or ColorIndex.WarningDarkText;

    private static Color Darken(Color c) => Color.FromRgb(
        (byte)Math.Clamp(c.R * DarkMultiplier, 0, 255),
        (byte)Math.Clamp(c.G * DarkMultiplier, 0, 255),
        (byte)Math.Clamp(c.B * DarkMultiplier, 0, 255));

    private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static SolidColorBrush Freeze(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
