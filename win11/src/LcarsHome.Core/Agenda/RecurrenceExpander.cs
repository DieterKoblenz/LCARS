using LcarsHome.Core.Models;

namespace LcarsHome.Core.Agenda;

public static class RecurrenceExpander
{
    /// <summary>
    /// Returns every occurrence of <paramref name="item"/> that overlaps [from, to),
    /// ordered by start time. Zero-length items count as overlapping when they start inside the range.
    /// </summary>
    public static IEnumerable<AgendaOccurrence> Expand(AgendaItem item, DateTime from, DateTime to)
    {
        if (to <= from)
            yield break;

        if (item.Recurrence == Recurrence.None)
        {
            if (Overlaps(item.Start, item.Duration, from, to))
                yield return new AgendaOccurrence(item, item.Start, 0);
            yield break;
        }

        // Jump close to the range instead of stepping from the very first occurrence.
        int n = Math.Max(0, FirstCandidate(item, from));
        while (true)
        {
            var start = OccurrenceStart(item, n);
            if (start >= to)
                yield break;
            if (Overlaps(start, item.Duration, from, to))
                yield return new AgendaOccurrence(item, start, n);
            n++;
        }
    }

    /// <summary>All occurrences of all items in [from, to), ordered by start.</summary>
    public static List<AgendaOccurrence> ExpandAll(IEnumerable<AgendaItem> items, DateTime from, DateTime to) =>
        items.SelectMany(i => Expand(i, from, to))
             .OrderBy(o => o.Start)
             .ThenBy(o => o.Item.Description, StringComparer.CurrentCultureIgnoreCase)
             .ToList();

    public static DateTime OccurrenceStart(AgendaItem item, int n) => item.Recurrence switch
    {
        Recurrence.Weekly => item.Start.AddDays(7.0 * n),
        // Always offset from the original start so 31 Jan -> 28 Feb -> 31 Mar does not drift.
        Recurrence.Monthly => item.Start.AddMonths(n),
        Recurrence.Annually => item.Start.AddYears(n),
        _ => item.Start,
    };

    private static int FirstCandidate(AgendaItem item, DateTime from)
    {
        var lookBack = from - item.Duration - item.Start;
        if (lookBack <= TimeSpan.Zero)
            return 0;
        return item.Recurrence switch
        {
            Recurrence.Weekly => (int)Math.Floor(lookBack.TotalDays / 7.0) - 1,
            Recurrence.Monthly => (int)Math.Floor(lookBack.TotalDays / 31.0) - 1,
            Recurrence.Annually => (int)Math.Floor(lookBack.TotalDays / 366.0) - 1,
            _ => 0,
        };
    }

    private static bool Overlaps(DateTime start, TimeSpan duration, DateTime from, DateTime to)
    {
        var end = start + duration;
        if (duration <= TimeSpan.Zero)
            return start >= from && start < to;
        return start < to && end > from;
    }
}
