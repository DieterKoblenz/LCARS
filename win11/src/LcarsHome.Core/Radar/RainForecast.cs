using System.Globalization;

namespace LcarsHome.Core.Radar;

/// <summary>Rain expected at one place in the coming two hours, per five minutes.</summary>
public sealed record RainForecast(IReadOnlyList<(DateTime time, double mmPerHour)> Entries)
{
    /// <summary>Less than this is dry.</summary>
    public const double Threshold = 0.1;

    /// <summary>When the rain starts (the first wet entry), or null when it stays dry.</summary>
    public DateTime? Incoming => Entries.FirstOrDefault(e => e.mmPerHour >= Threshold) is var e && e.mmPerHour >= Threshold ? e.time : null;

    /// <summary>When it is dry again after the rain (three dry entries in a row, as the radar did), or null.</summary>
    public DateTime? Clear
    {
        get
        {
            int first = -1;
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].mmPerHour >= Threshold) { first = i; break; }
            }
            if (first < 0)
                return null;
            for (int i = first + 1; i + RadarProcessor.ClearFrames <= Entries.Count; i++)
            {
                bool dry = true;
                for (int j = i; j < i + RadarProcessor.ClearFrames; j++)
                    dry &= Entries[j].mmPerHour < Threshold;
                if (dry)
                    return Entries[i].time;
            }
            return null;
        }
    }

    /// <summary>Buienradar's rain forecast for a place (no key needed).</summary>
    public static string Address(double lat, double lon) => string.Format(CultureInfo.InvariantCulture,
        "https://gpsgadget.buienradar.nl/data/raintext?lat={0:0.00}&lon={1:0.00}", lat, lon);

    public static async Task<RainForecast> FetchAsync(HttpClient http, double lat, double lon, DateTime now, CancellationToken ct = default)
    {
        var text = await http.GetStringAsync(Address(lat, lon), ct).ConfigureAwait(false);
        return Parse(text, now);
    }

    /// <summary>
    /// Lines of "value|HH:mm": value 0..255, rain in mm/h is 10^((value-109)/32). Times are local;
    /// those before <paramref name="now"/> minus 12 hours are tomorrow (the list can pass midnight).
    /// </summary>
    public static RainForecast Parse(string text, DateTime now)
    {
        var entries = new List<(DateTime, double)>();
        DateTime? last = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            var bar = line.IndexOf('|');
            if (bar <= 0)
                continue;
            if (!int.TryParse(line[..bar], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                continue;
            if (!TimeSpan.TryParseExact(line[(bar + 1)..], "hh\\:mm", CultureInfo.InvariantCulture, out var tod))
                continue;
            var t = now.Date + tod;
            if (last is DateTime l && t < l)
                t = t.AddDays(1);
            else if (last == null && t < now.AddHours(-12))
                t = t.AddDays(1);
            last = t;
            double mm = value <= 0 ? 0 : Math.Pow(10, (value - 109) / 32.0);
            entries.Add((t, mm));
        }
        if (entries.Count == 0)
            throw new FormatException("No rain forecast in the answer.");
        return new RainForecast(entries);
    }
}
