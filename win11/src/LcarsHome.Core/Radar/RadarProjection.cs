namespace LcarsHome.Core.Radar;

/// <summary>
/// Where a place is on Buienradar's 500×512 RadarMapRainNL picture. Fitted on six places that can be
/// found on the map (Den Helder, Hoek van Holland, Leeuwarden, Groningen, Sittard, Maastricht);
/// within about two pixels (two kilometres) over the Netherlands.
/// </summary>
public static class RadarProjection
{
    public const int Width = 500;
    public const int Height = 512;

    public static (int x, int y) ToPixel(double lat, double lon)
    {
        double x = -52.3512 + 0.83406 * lat + 51.38588 * lon;
        double y = 5322.2128 - 97.25768 * lat + 1.20390 * lon;
        return ((int)Math.Round(Math.Clamp(x, 0, Width - 1)), (int)Math.Round(Math.Clamp(y, 0, Height - 1)));
    }
}
