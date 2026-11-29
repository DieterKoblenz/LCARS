using LcarsHome.Core.Radar;

namespace LcarsHome.Core.Tests;

public class RainForecastTests
{
    private static string Lines(params (int v, string t)[] e) => string.Join("\r\n", e.Select(x => $"{x.v:000}|{x.t}")) + "\r\n";

    [Fact]
    public void DryStaysDry()
    {
        var f = RainForecast.Parse(Lines((0, "20:05"), (0, "20:10"), (0, "20:15"), (0, "20:20")), new DateTime(2026, 11, 29, 20, 2, 0));
        Assert.Equal(4, f.Entries.Count);
        Assert.Null(f.Incoming);
        Assert.Null(f.Clear);
    }

    [Fact]
    public void RainComesAndGoes()
    {
        var f = RainForecast.Parse(Lines((0, "23:45"), (77, "23:50"), (120, "23:55"), (0, "00:00"), (0, "00:05"), (0, "00:10"), (0, "00:15")),
            new DateTime(2026, 11, 29, 23, 42, 0));
        Assert.Equal(new DateTime(2026, 11, 29, 23, 50, 0), f.Incoming);
        Assert.Equal(new DateTime(2026, 11, 30, 0, 0, 0), f.Clear);
        Assert.InRange(f.Entries[2].mmPerHour, 2, 2.3);
    }

    [Fact]
    public void LightDrizzleIsDry()
    {
        var f = RainForecast.Parse(Lines((30, "10:00"), (0, "10:05")), new DateTime(2026, 11, 29, 9, 58, 0));
        Assert.Null(f.Incoming);
    }

    [Fact]
    public void ProjectionPutsPlacesOnTheMap()
    {
        // Munstergeleen (next to Sittard) and Den Helder, checked on the map
        Assert.Equal((292, 372), RadarProjection.ToPixel(50.975, 5.865));
        var (x, y) = RadarProjection.ToPixel(52.96, 4.76);
        Assert.InRange(x, 234, 240);
        Assert.InRange(y, 174, 180);
    }
}
