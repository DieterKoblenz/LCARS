using System.Windows.Media;

namespace LcarsHome.Services;

/// <summary>Colours an agenda item can be tagged with.</summary>
public static class Palette
{
    public static readonly Color[] AgendaColors =
    {
        Color.FromRgb(0xFF, 0x99, 0x00), // orange
        Color.FromRgb(0x99, 0x99, 0xFF), // blue
        Color.FromRgb(0xCC, 0x99, 0xCC), // lilac
        Color.FromRgb(0xCC, 0x66, 0x66), // red
        Color.FromRgb(0x99, 0xCC, 0xFF), // sky
        Color.FromRgb(0xFF, 0xCC, 0x99), // tan
    };

    public static Brush AgendaBrush(int index)
    {
        var b = new SolidColorBrush(AgendaColors[((index % AgendaColors.Length) + AgendaColors.Length) % AgendaColors.Length]);
        b.Freeze();
        return b;
    }
}
