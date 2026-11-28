using System.Globalization;
using System.Text.RegularExpressions;
using LcarsHome.Core.Data;
using LcarsHome.Core.HomeAssistant;
using LcarsHome.Core.Models;

namespace LcarsHome.Core.Sync;

/// <summary>A Home Assistant calendar shown in the LCARS agenda.</summary>
/// <param name="EntityId">calendar.* entity</param>
/// <param name="ColorIndex">LCARS colour for its events (unless LCARS gave an event another one)</param>
/// <param name="Writable">New LCARS appointments go here, and its events can be changed from LCARS</param>
public sealed record AgendaCalendar(string EntityId, int ColorIndex, bool Writable);

/// <summary>
/// An event, or a whole series of them, from a calendar. Series whose rule LCARS can show
/// (every week, month or year) become one recurring LCARS item; other recurring events are
/// coupled per occurrence.
/// </summary>
public sealed record AgendaRemote(AgendaCalendar Calendar, HaEvent Event, Recurrence Recurrence)
{
    public bool IsSeries => Recurrence != Recurrence.None;
    public string Id => IsSeries ? $"{Calendar.EntityId}|{Event.Uid}" : $"{Calendar.EntityId}|{Event.Uid}|{Event.RecurrenceId}";
}

public sealed partial class AgendaAdapter(IHaClient ha, AgendaRepository repo, IReadOnlyList<AgendaCalendar> calendars, Func<DateTime>? clock = null)
    : SyncAdapter<AgendaItem, AgendaRemote>
{
    public static readonly TimeSpan PastWindow = TimeSpan.FromDays(31);
    public static readonly TimeSpan FutureWindow = TimeSpan.FromDays(400);
    private readonly Dictionary<string, HaFeatures> features = [];

    public override string Kind => "agenda";

    private DateTime Now => (clock ?? (() => DateTime.Now))();
    private DateTime WindowFrom => Now.Date - PastWindow;
    private DateTime WindowTo => Now.Date + FutureWindow;
    private AgendaCalendar? WriteCalendar => calendars.FirstOrDefault(c => c.Writable);

    // ---- LCARS metadata in the event description ------------------------------
    // "LCARS: color=21 alarm=15 since=1985-03-01" on the last line; only what differs from the defaults.

    [GeneratedRegex(@"(?:^|\n)LCARS:([^\n]*)\s*$")]
    private static partial Regex MetaLine();

    public sealed record Meta(int? Color, int? Alarm, DateTime? Since);

    public static (string text, Meta meta) ReadMeta(string? description)
    {
        var d = (description ?? "").Replace("\r\n", "\n");
        var m = MetaLine().Match(d);
        if (!m.Success)
            return (d.Trim(), new Meta(null, null, null));
        int? color = null, alarm = null;
        DateTime? since = null;
        foreach (var part in m.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2)
                continue;
            if (kv[0] == "color" && int.TryParse(kv[1], out var c)) color = c;
            if (kv[0] == "alarm" && int.TryParse(kv[1], out var a)) alarm = a;
            if (kv[0] == "since" && DateTime.TryParseExact(kv[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var s)) since = s;
        }
        return (d[..m.Index].Trim(), new Meta(color, alarm, since));
    }

    public static string? WriteMeta(string text, Meta meta)
    {
        var parts = new List<string>();
        if (meta.Color is int c) parts.Add($"color={c}");
        if (meta.Alarm is int a) parts.Add($"alarm={a}");
        if (meta.Since is DateTime s) parts.Add($"since={s:yyyy-MM-dd}");
        var line = parts.Count > 0 ? "LCARS: " + string.Join(' ', parts) : "";
        var result = string.Join("\n", new[] { text.Trim(), line }.Where(x => x.Length > 0));
        return result.Length == 0 ? null : result;
    }

    // ---- recurrence rules ------------------------------------------------------

    /// <summary>The LCARS recurrence for a rule, or None when LCARS can't show it as one item.</summary>
    public static Recurrence FromRrule(string? rrule, DateTime start)
    {
        if (string.IsNullOrWhiteSpace(rrule))
            return Recurrence.None;
        var parts = rrule.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2)).Where(p => p.Length == 2)
            .ToDictionary(p => p[0].ToUpperInvariant(), p => p[1].ToUpperInvariant());
        var freq = parts.GetValueOrDefault("FREQ") switch
        {
            "WEEKLY" => Recurrence.Weekly,
            "MONTHLY" => Recurrence.Monthly,
            "YEARLY" => Recurrence.Annually,
            _ => Recurrence.None,
        };
        if (freq == Recurrence.None)
            return freq;
        foreach (var (k, v) in parts)
        {
            var ok = k switch
            {
                "FREQ" or "WKST" => true,
                "INTERVAL" => v == "1",
                "BYDAY" => freq == Recurrence.Weekly && v == start.DayOfWeek.ToString()[..2].ToUpperInvariant(),
                "BYMONTHDAY" => freq != Recurrence.Weekly && v == start.Day.ToString(CultureInfo.InvariantCulture),
                "BYMONTH" => freq == Recurrence.Annually && v == start.Month.ToString(CultureInfo.InvariantCulture),
                _ => false, // UNTIL, COUNT, BYSETPOS...
            };
            if (!ok)
                return Recurrence.None;
        }
        return freq;
    }

    public static string? ToRrule(Recurrence r) => r switch
    {
        Recurrence.Weekly => "FREQ=WEEKLY",
        Recurrence.Monthly => "FREQ=MONTHLY",
        Recurrence.Annually => "FREQ=YEARLY",
        _ => null,
    };

    // ---- conversions ---------------------------------------------------------

    /// <summary>The LCARS item for a remote event (without an id).</summary>
    public static AgendaItem ToLocal(AgendaRemote r)
    {
        var e = r.Event;
        var (_, meta) = ReadMeta(e.Description);
        var start = e.Start;
        var countYears = true;
        if (r.Recurrence == Recurrence.Annually)
        {
            if (meta.Since is DateTime since)
                start = since.Date + e.Start.TimeOfDay;
            else
                countYears = false;
        }
        return new AgendaItem
        {
            Description = e.Summary.Trim(),
            Start = start,
            Duration = e.End > e.Start ? e.End - e.Start : TimeSpan.Zero,
            Recurrence = r.Recurrence,
            AlarmMinutesBefore = meta.Alarm,
            ColorIndex = meta.Color ?? r.Calendar.ColorIndex,
            CountYears = countYears,
        };
    }

    private static bool IsAllDay(AgendaItem l) =>
        l.Start.TimeOfDay == TimeSpan.Zero && l.Duration >= TimeSpan.FromDays(1) && l.Duration.Ticks % TimeSpan.TicksPerDay == 0;

    private static HaNewEvent ToRemote(AgendaItem l, AgendaCalendar cal, string? keepText)
    {
        var allDay = IsAllDay(l);
        // Home Assistant needs the end after the start.
        var end = l.Start + (l.Duration > TimeSpan.Zero ? l.Duration : TimeSpan.FromMinutes(1));
        var meta = new Meta(
            l.ColorIndex != cal.ColorIndex ? l.ColorIndex : null,
            l.AlarmMinutesBefore,
            l.Recurrence == Recurrence.Annually && l.CountYears ? l.Start.Date : null);
        return new HaNewEvent(l.Description.Trim(), l.Start, end, allDay, WriteMeta(keepText ?? "", meta), ToRrule(l.Recurrence));
    }

    // ---- adapter -------------------------------------------------------------

    public override List<AgendaItem> LoadLocal() => repo.GetAll();
    public override AgendaItem? ReloadLocal(string key) => long.TryParse(key, out var id) ? repo.Get(id) : null;
    public override string LocalKey(AgendaItem l) => l.Id.ToString(CultureInfo.InvariantCulture);
    public override string LocalFp(AgendaItem l) =>
        string.Join("\u0001", l.Description, l.Start.Ticks, l.Duration.Ticks, (int)l.Recurrence, l.AlarmMinutesBefore, l.ColorIndex, l.CountYears);

    public override string LocalMatchKey(AgendaItem l) => MatchKey(l);
    public override string RemoteMatchKey(AgendaRemote r) => MatchKey(ToLocal(r));

    private static string MatchKey(AgendaItem l) => l.Recurrence == Recurrence.None
        ? $"{l.Description.Trim().ToLowerInvariant()}|{l.Start:yyyyMMddHHmm}"
        : $"{l.Description.Trim().ToLowerInvariant()}|{(int)l.Recurrence}|{Anchor(l.Recurrence, l.Start)}";

    private static string Anchor(Recurrence r, DateTime start) => r switch
    {
        Recurrence.Weekly => $"{start.DayOfWeek} {start:HHmm}",
        Recurrence.Monthly => $"{start.Day} {start:HHmm}",
        Recurrence.Annually => $"{start:MMdd HHmm}",
        _ => start.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture),
    };

    public override bool InRemoteScope(AgendaItem l) =>
        l.Recurrence != Recurrence.None || (l.Start + l.Duration >= WindowFrom && l.Start < WindowTo);

    public override bool CanCreateRemote(AgendaItem l) => WriteCalendar != null && l.Description.Trim().Length > 0;

    public override async Task<List<AgendaRemote>> LoadRemoteAsync(CancellationToken ct)
    {
        var list = new List<AgendaRemote>();
        foreach (var cal in calendars)
            list.AddRange(Group(cal, await ha.GetEventsAsync(cal.EntityId, WindowFrom, WindowTo, ct)));
        return list;
    }

    /// <summary>Turns the expanded events of one calendar into series and single events.</summary>
    public static List<AgendaRemote> Group(AgendaCalendar cal, IEnumerable<HaEvent> events)
    {
        var list = new List<AgendaRemote>();
        var seenSeries = new HashSet<string>();
        foreach (var e in events.OrderBy(e => e.Start))
        {
            var rec = e.RecurrenceId != null ? FromRrule(e.Rrule, e.Start) : Recurrence.None;
            if (rec != Recurrence.None)
            {
                // The earliest occurrence in the window stands for the series.
                if (seenSeries.Add(e.Uid))
                    list.Add(new AgendaRemote(cal, e, rec));
            }
            else
                list.Add(new AgendaRemote(cal, e, Recurrence.None));
        }
        return list;
    }

    public override string RemoteId(AgendaRemote r) => r.Id;

    public override string RemoteFp(AgendaRemote r)
    {
        var e = r.Event;
        // For a series the first occurrence in the window moves with time, so only its pattern counts.
        var when = r.IsSeries ? Anchor(r.Recurrence, e.Start) + "|" + e.Rrule : e.Start.Ticks.ToString(CultureInfo.InvariantCulture);
        return string.Join("\u0001", e.Summary, e.Description, when, (e.End - e.Start).Ticks, e.AllDay);
    }

    private async Task<HaFeatures> Features(string entityId, CancellationToken ct)
    {
        if (!features.TryGetValue(entityId, out var f))
            features[entityId] = f = await ha.GetFeaturesAsync(entityId, ct);
        return f;
    }

    private async Task<AgendaRemote?> FindCreated(AgendaCalendar cal, AgendaItem l, ISet<string> known, CancellationToken ct)
    {
        var events = await ha.GetEventsAsync(cal.EntityId, l.Start.AddDays(-1), l.Start.AddDays(1), ct);
        var summary = l.Description.Trim();
        return Group(cal, events).FirstOrDefault(r => !known.Contains(r.Id) && r.Event.Summary.Trim() == summary &&
            Math.Abs((r.Event.Start - l.Start).TotalMinutes) < 1);
    }

    public override async Task<AgendaRemote?> CreateRemoteAsync(AgendaItem l, ISet<string> known, CancellationToken ct)
    {
        var cal = WriteCalendar ?? throw new HaException("No calendar to write to");
        await ha.CreateEventAsync(cal.EntityId, ToRemote(l, cal, null), ct);
        return await FindCreated(cal, l, known, ct);
    }

    public override async Task<AgendaRemote?> UpdateRemoteAsync(AgendaItem l, AgendaRemote r, ISet<string> known, CancellationToken ct)
    {
        var cal = r.Calendar;
        if (!cal.Writable)
            throw new HaException($"{cal.EntityId} is read-only in LCARS; change \"{r.Event.Summary}\" in Home Assistant.");
        var (text, _) = ReadMeta(r.Event.Description);
        var ev = ToRemote(l, cal, text);
        // A series is changed as a whole, a single occurrence on its own.
        var recurrenceId = r.IsSeries ? null : r.Event.RecurrenceId;
        var f = await Features(cal.EntityId, ct);
        if (f.HasFlag(HaFeatures.Update))
        {
            await ha.UpdateEventAsync(cal.EntityId, r.Event.Uid, recurrenceId, ev, ct);
        }
        else
        {
            // Google calendars can only create and delete.
            await ha.DeleteEventAsync(cal.EntityId, r.Event.Uid, recurrenceId, ct);
            await ha.CreateEventAsync(cal.EntityId, ev, ct);
        }
        return await FindCreated(cal, l, new HashSet<string>(known.Where(k => k != r.Id)), ct);
    }

    public override Task DeleteRemoteAsync(AgendaRemote r, CancellationToken ct)
    {
        if (!r.Calendar.Writable)
            throw new HaException($"{r.Calendar.EntityId} is read-only in LCARS; delete \"{r.Event.Summary}\" in Home Assistant.");
        return ha.DeleteEventAsync(r.Calendar.EntityId, r.Event.Uid, r.IsSeries ? null : r.Event.RecurrenceId, ct);
    }

    public override AgendaItem? CreateLocal(AgendaRemote r)
    {
        var l = ToLocal(r);
        repo.Save(l);
        return l;
    }

    public override AgendaItem UpdateLocal(AgendaItem l, AgendaRemote r)
    {
        var n = ToLocal(r);
        n.Id = l.Id;
        // Same pattern as before: keep the local start of a series (the remote one is just the first in the window).
        if (r.IsSeries && l.Recurrence == n.Recurrence && Anchor(l.Recurrence, l.Start) == Anchor(n.Recurrence, n.Start))
            n.Start = l.Start;
        if (LocalFp(n) != LocalFp(l))
            repo.Save(n);
        return n;
    }

    public override void DeleteLocal(AgendaItem l) => repo.Delete(l.Id);
}
