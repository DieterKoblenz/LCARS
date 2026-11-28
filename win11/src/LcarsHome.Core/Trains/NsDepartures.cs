using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace LcarsHome.Core.Trains;

/// <summary>One departure from the NS departures board.</summary>
public sealed record NsDeparture(
    DateTime Planned,
    DateTime Actual,
    string Direction,
    string PlannedTrack,
    string ActualTrack,
    string Category,
    bool Cancelled,
    IReadOnlyList<NsMessage> Messages)
{
    public int DelayMinutes => (int)Math.Round((Actual - Planned).TotalMinutes);
    public bool TrackChanged => ActualTrack.Length > 0 && !string.Equals(ActualTrack, PlannedTrack, StringComparison.OrdinalIgnoreCase);
    public string Track => ActualTrack.Length > 0 ? ActualTrack : PlannedTrack;
}

public sealed record NsMessage(string Text, bool Serious);

/// <summary>
/// The original scraped ns.nl, which no longer works. This uses the NS Reisinformatie API
/// (a free key from apiportal.ns.nl).
/// </summary>
public static partial class NsDepartures
{
    public const string Address = "https://gateway.apiportal.ns.nl/reisinformatie-api/api/v2/departures";

    public static async Task<(List<NsDeparture> departures, int bytes)> FetchAsync(HttpClient http, string key, string station, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{Address}?station={Uri.EscapeDataString(station)}&maxJourneys=20");
        req.Headers.Add("Ocp-Apim-Subscription-Key", key);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var resp = await http.SendAsync(req, ct).ConfigureAwait(false);
        var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"NS API answered {(int)resp.StatusCode}: {body}");
        return (Parse(body), body.Length);
    }

    public static List<NsDeparture> Parse(string json)
    {
        var list = new List<NsDeparture>();
        var arr = JsonNode.Parse(json)?["payload"]?["departures"] as JsonArray ?? [];
        foreach (var d in arr)
        {
            if (d is null)
                continue;
            var planned = Time((string?)d["plannedDateTime"]);
            if (planned is null)
                continue;
            var messages = new List<NsMessage>();
            foreach (var m in d["messages"] as JsonArray ?? [])
            {
                var text = ((string?)m?["message"])?.Trim();
                if (!string.IsNullOrEmpty(text))
                    messages.Add(new NsMessage(text, (string?)m?["style"] == "WARNING"));
            }
            list.Add(new NsDeparture(
                planned.Value,
                Time((string?)d["actualDateTime"]) ?? planned.Value,
                ((string?)d["direction"] ?? "").Trim(),
                ((string?)d["plannedTrack"] ?? "").Trim(),
                ((string?)d["actualTrack"] ?? "").Trim(),
                ((string?)d["product"]?["longCategoryName"] ?? (string?)d["trainCategory"] ?? "").Trim(),
                d["cancelled"]?.GetValue<bool>() == true,
                messages));
        }
        return list;
    }

    [GeneratedRegex(@"([+-]\d{2})(\d{2})$")]
    private static partial Regex Offset();

    private static DateTime? Time(string? s)
    {
        if (string.IsNullOrEmpty(s))
            return null;
        // "2026-11-28T22:47:00+0100": the offset has no colon.
        s = Offset().Replace(s, "$1:$2");
        return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.LocalDateTime : null;
    }
}
