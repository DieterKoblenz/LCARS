using System.Globalization;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LcarsHome.Core.HomeAssistant;

/// <summary>
/// Talks to Home Assistant with a long-lived access token: the WebSocket API for to-do items and
/// calendar changes, the REST API for entity states and calendar events.
/// </summary>
public sealed class HaClient : IHaClient, IDisposable
{
    private readonly Uri baseUri;
    private readonly string token;
    private readonly HttpClient http;
    private readonly SemaphoreSlim wsLock = new(1, 1);
    private ClientWebSocket? ws;
    private int nextId = 1;

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public HaClient(string url, string token)
    {
        baseUri = new Uri(url.TrimEnd('/') + "/");
        this.token = token;
        http = new HttpClient { BaseAddress = baseUri, Timeout = Timeout };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    public void Dispose()
    {
        ws?.Dispose();
        http.Dispose();
    }

    // ---- REST -------------------------------------------------------------

    private async Task<JsonNode?> GetJsonAsync(string path, CancellationToken ct)
    {
        using var resp = await http.GetAsync(path, ct).ConfigureAwait(false);
        var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new HaException($"Home Assistant answered {(int)resp.StatusCode} for {path.Split('?')[0]}: {body}");
        return JsonNode.Parse(body);
    }

    /// <summary>An entity's state and attributes (/api/states/&lt;id&gt;), or null when Home Assistant doesn't know it.</summary>
    public async Task<JsonNode?> GetStateAsync(string entityId, CancellationToken ct = default)
    {
        var path = "api/states/" + Uri.EscapeDataString(entityId);
        using var resp = await http.GetAsync(path, ct).ConfigureAwait(false);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;
        var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new HaException($"Home Assistant answered {(int)resp.StatusCode} for api/states: {body}");
        return JsonNode.Parse(body);
    }

    /// <summary>An entity's states between two times (/api/history/period); the first record has the attributes.</summary>
    public Task<JsonNode?> GetHistoryAsync(string entityId, DateTime from, DateTime to, CancellationToken ct = default)
    {
        static string Utc(DateTime t) => Uri.EscapeDataString(t.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
        return GetJsonAsync($"api/history/period/{Utc(from)}?filter_entity_id={Uri.EscapeDataString(entityId)}&end_time={Utc(to)}&minimal_response", ct);
    }

    public async Task<HaFeatures> GetFeaturesAsync(string entityId, CancellationToken ct = default)
    {
        var state = await GetJsonAsync("api/states/" + Uri.EscapeDataString(entityId), ct).ConfigureAwait(false);
        return (HaFeatures)(state?["attributes"]?["supported_features"]?.GetValue<int>() ?? 0);
    }

    public async Task<List<HaEvent>> GetEventsAsync(string entityId, DateTime from, DateTime to, CancellationToken ct = default)
    {
        var path = $"api/calendars/{Uri.EscapeDataString(entityId)}?start={Uri.EscapeDataString(Iso(from))}&end={Uri.EscapeDataString(Iso(to))}";
        var arr = await GetJsonAsync(path, ct).ConfigureAwait(false) as JsonArray ?? [];
        var list = new List<HaEvent>();
        foreach (var e in arr)
        {
            if (e is null)
                continue;
            var (start, allDay) = ParseTime(e["start"]);
            var (end, _) = ParseTime(e["end"]);
            list.Add(new HaEvent(
                Uid: (string?)e["uid"] ?? "",
                Summary: (string?)e["summary"] ?? "",
                Start: start,
                End: end,
                AllDay: allDay,
                Description: (string?)e["description"],
                RecurrenceId: (string?)e["recurrence_id"],
                Rrule: (string?)e["rrule"]));
        }
        return list;
    }

    internal static (DateTime time, bool allDay) ParseTime(JsonNode? n)
    {
        if (n?["dateTime"] is JsonNode dt)
            return (DateTimeOffset.Parse((string)dt!, CultureInfo.InvariantCulture).LocalDateTime, false);
        if (n?["date"] is JsonNode d)
            return (DateTime.ParseExact((string)d!, "yyyy-MM-dd", CultureInfo.InvariantCulture), true);
        throw new HaException("Calendar event without a start or end time");
    }

    /// <summary>Local time with its UTC offset, as Home Assistant expects.</summary>
    internal static string Iso(DateTime local) =>
        new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), TimeZoneInfo.Local.GetUtcOffset(local))
            .ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    // ---- WebSocket ----------------------------------------------------------

    private async Task<ClientWebSocket> ConnectAsync(CancellationToken ct)
    {
        if (ws is { State: WebSocketState.Open })
            return ws;
        ws?.Dispose();
        ws = null;

        var scheme = baseUri.Scheme == "https" ? "wss" : "ws";
        var uri = new UriBuilder(baseUri) { Scheme = scheme, Port = baseUri.Port, Path = baseUri.AbsolutePath.TrimEnd('/') + "/api/websocket" }.Uri;
        var socket = new ClientWebSocket();
        try
        {
            await socket.ConnectAsync(uri, ct).ConfigureAwait(false);
            var hello = await ReceiveAsync(socket, ct).ConfigureAwait(false);
            if ((string?)hello["type"] != "auth_required")
                throw new HaException("Unexpected greeting from Home Assistant");
            await SendAsync(socket, new JsonObject { ["type"] = "auth", ["access_token"] = token }, ct).ConfigureAwait(false);
            var auth = await ReceiveAsync(socket, ct).ConfigureAwait(false);
            if ((string?)auth["type"] != "auth_ok")
                throw new HaException("Home Assistant refused the access token: " + ((string?)auth["message"] ?? (string?)auth["type"]));
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        ws = socket;
        return socket;
    }

    private static async Task SendAsync(ClientWebSocket socket, JsonObject msg, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(msg.ToJsonString());
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
    }

    private static async Task<JsonNode> ReceiveAsync(ClientWebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[16384];
        using var ms = new MemoryStream();
        while (true)
        {
            var r = await socket.ReceiveAsync(buffer, ct).ConfigureAwait(false);
            if (r.MessageType == WebSocketMessageType.Close)
                throw new HaException("Home Assistant closed the connection");
            ms.Write(buffer, 0, r.Count);
            if (r.EndOfMessage)
                break;
        }
        return JsonNode.Parse(ms.ToArray()) ?? throw new HaException("Empty message from Home Assistant");
    }

    /// <summary>Sends one command and waits for its result.</summary>
    private async Task<JsonNode?> CommandAsync(JsonObject cmd, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Timeout);
        await wsLock.WaitAsync(timeout.Token).ConfigureAwait(false);
        try
        {
            ClientWebSocket socket;
            try
            {
                socket = await ConnectAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not HaException)
            {
                throw new HaException("Can't reach Home Assistant: " + e.Message, e);
            }
            var id = nextId++;
            cmd["id"] = id;
            try
            {
                await SendAsync(socket, cmd, timeout.Token).ConfigureAwait(false);
                while (true)
                {
                    var msg = await ReceiveAsync(socket, timeout.Token).ConfigureAwait(false);
                    if (msg["id"]?.GetValue<int>() != id)
                        continue;
                    if (msg["success"]?.GetValue<bool>() == true)
                        return msg["result"];
                    var err = msg["error"];
                    throw new HaException($"{cmd["type"]} failed: {(string?)err?["message"] ?? "unknown error"}");
                }
            }
            catch (Exception e) when (e is not HaException)
            {
                ws?.Dispose();
                ws = null;
                throw new HaException("Lost the connection to Home Assistant: " + e.Message, e);
            }
        }
        finally
        {
            wsLock.Release();
        }
    }

    private Task<JsonNode?> CallServiceAsync(string domain, string service, string entityId, JsonObject data, CancellationToken ct) =>
        CommandAsync(new JsonObject
        {
            ["type"] = "call_service",
            ["domain"] = domain,
            ["service"] = service,
            ["target"] = new JsonObject { ["entity_id"] = entityId },
            ["service_data"] = data,
        }, ct);

    public async Task<List<HaTodoItem>> GetTodoItemsAsync(string entityId, CancellationToken ct = default)
    {
        var result = await CommandAsync(new JsonObject { ["type"] = "todo/item/list", ["entity_id"] = entityId }, ct).ConfigureAwait(false);
        var list = new List<HaTodoItem>();
        foreach (var i in result?["items"] as JsonArray ?? [])
        {
            if (i is null)
                continue;
            list.Add(new HaTodoItem((string?)i["uid"] ?? "", (string?)i["summary"] ?? "", (string?)i["status"] ?? "needs_action", (string?)i["description"]));
        }
        return list;
    }

    public async Task AddTodoItemAsync(string entityId, string summary, string? description, CancellationToken ct = default)
    {
        var data = new JsonObject { ["item"] = summary };
        if (description != null)
            data["description"] = description;
        await CallServiceAsync("todo", "add_item", entityId, data, ct).ConfigureAwait(false);
    }

    public async Task UpdateTodoItemAsync(string entityId, string uid, string? rename, string? description, string? status, CancellationToken ct = default)
    {
        var data = new JsonObject { ["item"] = uid };
        if (rename != null)
            data["rename"] = rename;
        if (description != null)
            data["description"] = description;
        if (status != null)
            data["status"] = status;
        await CallServiceAsync("todo", "update_item", entityId, data, ct).ConfigureAwait(false);
    }

    public async Task RemoveTodoItemAsync(string entityId, string uid, CancellationToken ct = default) =>
        await CallServiceAsync("todo", "remove_item", entityId, new JsonObject { ["item"] = uid }, ct).ConfigureAwait(false);

    private static JsonObject EventJson(HaNewEvent ev)
    {
        var o = new JsonObject
        {
            ["summary"] = ev.Summary,
            ["dtstart"] = ev.AllDay ? ev.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : Iso(ev.Start),
            ["dtend"] = ev.AllDay ? ev.End.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : Iso(ev.End),
        };
        if (!string.IsNullOrEmpty(ev.Description))
            o["description"] = ev.Description;
        if (!string.IsNullOrEmpty(ev.Rrule))
            o["rrule"] = ev.Rrule;
        return o;
    }

    public async Task CreateEventAsync(string entityId, HaNewEvent ev, CancellationToken ct = default) =>
        await CommandAsync(new JsonObject { ["type"] = "calendar/event/create", ["entity_id"] = entityId, ["event"] = EventJson(ev) }, ct).ConfigureAwait(false);

    public async Task DeleteEventAsync(string entityId, string uid, string? recurrenceId, CancellationToken ct = default)
    {
        var cmd = new JsonObject { ["type"] = "calendar/event/delete", ["entity_id"] = entityId, ["uid"] = uid };
        if (recurrenceId != null)
            cmd["recurrence_id"] = recurrenceId;
        await CommandAsync(cmd, ct).ConfigureAwait(false);
    }

    public async Task UpdateEventAsync(string entityId, string uid, string? recurrenceId, HaNewEvent ev, CancellationToken ct = default)
    {
        var cmd = new JsonObject { ["type"] = "calendar/event/update", ["entity_id"] = entityId, ["uid"] = uid, ["event"] = EventJson(ev) };
        if (recurrenceId != null)
            cmd["recurrence_id"] = recurrenceId;
        await CommandAsync(cmd, ct).ConfigureAwait(false);
    }
}
