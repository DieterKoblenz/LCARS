namespace LcarsHome.Core.HomeAssistant;

/// <summary>An item on a Home Assistant to-do list (todo/item/list).</summary>
public sealed record HaTodoItem(string Uid, string Summary, string Status, string? Description = null)
{
    public bool IsOpen => Status == "needs_action";
}

/// <summary>
/// One event as Home Assistant's calendar API returns it. Recurring events come expanded:
/// each occurrence has the series' <see cref="Uid"/> and <see cref="Rrule"/> plus its own
/// <see cref="RecurrenceId"/>.
/// </summary>
public sealed record HaEvent(
    string Uid,
    string Summary,
    DateTime Start,
    DateTime End,
    bool AllDay,
    string? Description = null,
    string? RecurrenceId = null,
    string? Rrule = null);

/// <summary>What LCARS needs to create an event (calendar/event/create).</summary>
public sealed record HaNewEvent(string Summary, DateTime Start, DateTime End, bool AllDay, string? Description, string? Rrule);

/// <summary>Bits of the supported_features attribute of calendar and todo entities.</summary>
[Flags]
public enum HaFeatures
{
    None = 0,
    Create = 1,
    Delete = 2,
    Update = 4,
    // todo only
    Move = 8,
    SetDescription = 64,
}

public sealed class HaException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The Home Assistant calls LCARS uses. <see cref="HaClient"/> implements it over the WebSocket and REST APIs.</summary>
public interface IHaClient
{
    Task<HaFeatures> GetFeaturesAsync(string entityId, CancellationToken ct = default);

    Task<List<HaTodoItem>> GetTodoItemsAsync(string entityId, CancellationToken ct = default);
    Task AddTodoItemAsync(string entityId, string summary, string? description, CancellationToken ct = default);
    Task UpdateTodoItemAsync(string entityId, string uid, string? rename, string? description, string? status, CancellationToken ct = default);
    Task RemoveTodoItemAsync(string entityId, string uid, CancellationToken ct = default);

    Task<List<HaEvent>> GetEventsAsync(string entityId, DateTime from, DateTime to, CancellationToken ct = default);
    Task CreateEventAsync(string entityId, HaNewEvent ev, CancellationToken ct = default);
    /// <summary>Deletes an event; with a recurrence id only that occurrence, otherwise the whole series.</summary>
    Task DeleteEventAsync(string entityId, string uid, string? recurrenceId, CancellationToken ct = default);
    Task UpdateEventAsync(string entityId, string uid, string? recurrenceId, HaNewEvent ev, CancellationToken ct = default);
}
