using LcarsHome.Core.HomeAssistant;

namespace LcarsHome.Core.Tests;

/// <summary>An in-memory Home Assistant with to-do lists and calendars.</summary>
public sealed class FakeHa : IHaClient
{
    public Dictionary<string, List<HaTodoItem>> Todo { get; } = [];
    public Dictionary<string, List<StoredEvent>> Calendars { get; } = [];
    public Dictionary<string, HaFeatures> Features { get; } = [];
    public int Calls { get; private set; }
    public bool Offline { get; set; }
    private int next = 1;

    public sealed class StoredEvent
    {
        public string Uid = "";
        public HaNewEvent Event = null!;
        public HashSet<DateTime> Excluded = [];
    }

    private void Hit()
    {
        Calls++;
        if (Offline)
            throw new HaException("offline");
    }

    public List<HaTodoItem> List(string e) => Todo.TryGetValue(e, out var l) ? l : Todo[e] = [];

    public Task<HaFeatures> GetFeaturesAsync(string entityId, CancellationToken ct = default)
    {
        Hit();
        return Task.FromResult(Features.GetValueOrDefault(entityId, HaFeatures.Create | HaFeatures.Delete | HaFeatures.Update | HaFeatures.SetDescription));
    }

    public Task<List<HaTodoItem>> GetTodoItemsAsync(string entityId, CancellationToken ct = default)
    {
        Hit();
        return Task.FromResult(List(entityId).ToList());
    }

    public Task AddTodoItemAsync(string entityId, string summary, string? description, CancellationToken ct = default)
    {
        Hit();
        List(entityId).Add(new HaTodoItem("u" + next++, summary, "needs_action", description));
        return Task.CompletedTask;
    }

    public Task UpdateTodoItemAsync(string entityId, string uid, string? rename, string? description, string? status, CancellationToken ct = default)
    {
        Hit();
        var l = List(entityId);
        var i = l.FindIndex(x => x.Uid == uid);
        if (i < 0) throw new HaException("no such item");
        l[i] = l[i] with { Summary = rename ?? l[i].Summary, Description = description ?? l[i].Description, Status = status ?? l[i].Status };
        return Task.CompletedTask;
    }

    public Task RemoveTodoItemAsync(string entityId, string uid, CancellationToken ct = default)
    {
        Hit();
        List(entityId).RemoveAll(x => x.Uid == uid);
        return Task.CompletedTask;
    }

    public List<StoredEvent> Cal(string e) => Calendars.TryGetValue(e, out var l) ? l : Calendars[e] = [];

    public Task<List<HaEvent>> GetEventsAsync(string entityId, DateTime from, DateTime to, CancellationToken ct = default)
    {
        Hit();
        var list = new List<HaEvent>();
        foreach (var s in Cal(entityId))
        {
            var ev = s.Event;
            var dur = ev.End - ev.Start;
            for (int n = 0; n < 2000; n++)
            {
                var start = ev.Rrule switch
                {
                    null => ev.Start,
                    var r when r.Contains("WEEKLY") => ev.Start.AddDays(7 * n),
                    var r when r.Contains("MONTHLY") => ev.Start.AddMonths(n),
                    _ => ev.Start.AddYears(n),
                };
                if (start >= to || (ev.Rrule == null && n > 0))
                    break;
                if (start + dur >= from && !s.Excluded.Contains(start))
                    list.Add(new HaEvent(s.Uid, ev.Summary, start, start + dur, ev.AllDay, ev.Description,
                        ev.Rrule != null ? $"{s.Uid}_{start:yyyyMMddTHHmm}" : null, ev.Rrule));
            }
        }
        return Task.FromResult(list.OrderBy(e => e.Start).ToList());
    }

    public Task CreateEventAsync(string entityId, HaNewEvent ev, CancellationToken ct = default)
    {
        Hit();
        Cal(entityId).Add(new StoredEvent { Uid = "e" + next++, Event = ev });
        return Task.CompletedTask;
    }

    public Task DeleteEventAsync(string entityId, string uid, string? recurrenceId, CancellationToken ct = default)
    {
        Hit();
        var c = Cal(entityId);
        var s = c.FirstOrDefault(x => x.Uid == uid) ?? throw new HaException("no such event");
        if (recurrenceId == null)
            c.Remove(s);
        else
            s.Excluded.Add(DateTime.ParseExact(recurrenceId[(uid.Length + 1)..], "yyyyMMddTHHmm", null));
        return Task.CompletedTask;
    }

    public Task UpdateEventAsync(string entityId, string uid, string? recurrenceId, HaNewEvent ev, CancellationToken ct = default)
    {
        Hit();
        if (Features.TryGetValue(entityId, out var f) && !f.HasFlag(HaFeatures.Update))
            throw new HaException("update not supported");
        var s = Cal(entityId).FirstOrDefault(x => x.Uid == uid) ?? throw new HaException("no such event");
        if (recurrenceId != null)
            throw new NotSupportedException("fake: occurrence updates");
        s.Event = ev;
        return Task.CompletedTask;
    }
}
