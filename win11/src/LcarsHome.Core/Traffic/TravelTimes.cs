using System.Globalization;
using System.Text.Json.Nodes;
using LcarsHome.Core.HomeAssistant;

namespace LcarsHome.Core.Traffic;

/// <summary>How busy a route is compared with its normal travel time.</summary>
public enum TrafficLevel
{
    Unknown,
    Free,
    Busy,
    Jam,
}

/// <summary>
/// One route as a Home Assistant Waze Travel Time sensor reports it: the state is the travel time,
/// the attributes have duration (minutes), distance, route (the roads), origin and destination.
/// </summary>
public sealed record TravelRoute(
    string EntityId,
    string Name,
    double? Minutes,
    double? Distance,
    string Route,
    string Origin,
    string Destination,
    DateTime? Updated)
{
    /// <summary>The roads of the route: Waze gives them as "S100 - Centrum; A10; A2 - E35".</summary>
    public IReadOnlyList<string> Roads => TravelTimes.SplitRoute(Route);

    /// <summary>A map of the route (OpenStreetMap directions), or null without origin and destination.</summary>
    public string? MapAddress => TravelTimes.MapAddress(Origin, Destination);
}

/// <summary>A route with how it compares with normal: the normal time comes from the sensor's history.</summary>
public sealed record TravelReport(TravelRoute Route, double? NormalMinutes, string? Error = null)
{
    /// <summary>Minutes slower than normal (0 when as fast or faster).</summary>
    public double? DelayMinutes => Route.Minutes is double m && NormalMinutes is double n ? Math.Max(0, m - n) : null;

    public TrafficLevel Level(double jamMinutes) => TravelTimes.Classify(Route.Minutes, NormalMinutes, jamMinutes);

    /// <summary>When you get there if you leave now.</summary>
    public DateTime? ArrivalFrom(DateTime now) => Route.Minutes is double m ? now.AddMinutes(m) : null;
}

/// <summary>Reads Waze Travel Time sensors from Home Assistant.</summary>
public static class TravelTimes
{
    /// <summary>How far back the history goes to find the normal travel time.</summary>
    public static readonly TimeSpan HistorySpan = TimeSpan.FromDays(7);

    /// <summary>Minutes of delay that count as a traffic jam when the setting is empty.</summary>
    public const double DefaultJamMinutes = 5;

    public static async Task<TravelReport> FetchAsync(HaClient ha, string entityId, string name, DateTime now, CancellationToken ct = default)
    {
        var state = await ha.GetStateAsync(entityId, ct).ConfigureAwait(false);
        if (state == null)
            return new TravelReport(new TravelRoute(entityId, name, null, null, "", "", "", null), null, "Home Assistant has no sensor " + entityId);
        var route = ParseState(state, name);

        double? normal = null;
        try
        {
            var history = await ha.GetHistoryAsync(entityId, now - HistorySpan, now, ct).ConfigureAwait(false);
            normal = NormalMinutes(ParseHistory(history));
        }
        catch (HaException)
        {
            // Without history there is no normal to compare with; the travel time itself still shows.
        }
        return new TravelReport(route, normal);
    }

    /// <summary>Reads a sensor state (as /api/states/&lt;id&gt; returns it).</summary>
    public static TravelRoute ParseState(JsonNode state, string name)
    {
        var attr = state["attributes"] as JsonObject;
        string Attr(string key) => attr?[key] is JsonValue v ? v.ToString() : "";

        // The duration attribute is always minutes; the state follows the unit the user picked.
        double? minutes = Number(attr?["duration"]);
        minutes ??= ToMinutes(Number(state["state"]), Attr("unit_of_measurement"));

        var friendly = Attr("friendly_name");
        DateTime? updated = DateTime.TryParse(state["last_updated"]?.ToString(), CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var u) ? u.ToLocalTime() : null;

        return new TravelRoute(
            state["entity_id"]?.ToString() ?? "",
            name.Length > 0 ? name : friendly,
            minutes,
            Number(attr?["distance"]),
            Attr("route"),
            Attr("origin"),
            Attr("destination"),
            updated);
    }

    /// <summary>The travel times in a history answer (/api/history/period, minimal_response).</summary>
    public static List<double> ParseHistory(JsonNode? history)
    {
        var list = new List<double>();
        if (history is not JsonArray outer)
            return list;
        foreach (var series in outer.OfType<JsonArray>())
        {
            string unit = "";
            foreach (var item in series)
            {
                // The first record has the attributes (with the unit), the rest only state and time.
                if (item?["attributes"]?["unit_of_measurement"] is JsonValue uv)
                    unit = uv.ToString();
                if (ToMinutes(Number(item?["state"]), unit) is double m && m > 0)
                    list.Add(m);
            }
        }
        return list;
    }

    /// <summary>
    /// The normal travel time: the time most trips beat by little, the 20th percentile of the last week.
    /// That is the route without traffic jams, but not the one record-fast trip at night.
    /// </summary>
    public static double? NormalMinutes(IReadOnlyCollection<double> history)
    {
        if (history.Count < 3)
            return null;
        var sorted = history.OrderBy(x => x).ToArray();
        double pos = (sorted.Length - 1) * 0.2;
        int i = (int)Math.Floor(pos);
        double f = pos - i;
        return i + 1 < sorted.Length ? sorted[i] + (sorted[i + 1] - sorted[i]) * f : sorted[i];
    }

    /// <summary>
    /// Free, busy or a traffic jam: a jam is at least <paramref name="jamMinutes"/> minutes and a fifth slower
    /// than normal; busy is at least half of that.
    /// </summary>
    public static TrafficLevel Classify(double? minutes, double? normal, double jamMinutes = DefaultJamMinutes)
    {
        if (minutes is not double m || normal is not double n || n <= 0)
            return TrafficLevel.Unknown;
        double delay = m - n;
        if (delay >= jamMinutes && m >= n * 1.2)
            return TrafficLevel.Jam;
        if (delay >= jamMinutes / 2 && m >= n * 1.1)
            return TrafficLevel.Busy;
        return TrafficLevel.Free;
    }

    public static IReadOnlyList<string> SplitRoute(string route) =>
        route.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>OpenStreetMap car directions from origin to destination ("lat,lon" or a place name).</summary>
    public static string? MapAddress(string origin, string destination)
    {
        if (origin.Trim().Length == 0 || destination.Trim().Length == 0)
            return null;
        if (IsCoordinate(origin) && IsCoordinate(destination))
            return "https://www.openstreetmap.org/directions?engine=fossgis_osrm_car&route="
                + Uri.EscapeDataString(origin.Replace(" ", "")) + "%3B" + Uri.EscapeDataString(destination.Replace(" ", ""));
        return "https://www.openstreetmap.org/directions?engine=fossgis_osrm_car&from="
            + Uri.EscapeDataString(origin.Trim()) + "&to=" + Uri.EscapeDataString(destination.Trim());
    }

    private static bool IsCoordinate(string s)
    {
        var p = s.Split(',', StringSplitOptions.TrimEntries);
        return p.Length == 2
            && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) && Math.Abs(lat) <= 90
            && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) && Math.Abs(lon) <= 180;
    }

    private static double? ToMinutes(double? value, string unit) => value is not double v ? null : unit.Trim().ToLowerInvariant() switch
    {
        "s" => v / 60,
        "h" => v * 60,
        "d" => v * 1440,
        _ => v,
    };

    private static double? Number(JsonNode? node)
    {
        if (node is not JsonValue v)
            return null;
        if (v.TryGetValue<double>(out var d))
            return d;
        return double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && double.IsFinite(d) ? d : null;
    }
}
