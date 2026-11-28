using LcarsHome.Core.Models;

namespace LcarsHome.Core.Agenda;

public static class AlarmScheduler
{
    /// <summary>
    /// Occurrences whose alarm time falls in (after, upTo]. Call periodically with the
    /// previous check time as <paramref name="after"/> so no alarm fires twice or is skipped.
    /// </summary>
    public static List<AgendaOccurrence> DueAlarms(IEnumerable<AgendaItem> items, DateTime after, DateTime upTo)
    {
        var due = new List<AgendaOccurrence>();
        if (upTo <= after)
            return due;

        foreach (var item in items)
        {
            if (item.AlarmMinutesBefore is not int minutes)
                continue;

            var offset = TimeSpan.FromMinutes(minutes);
            // Alarm time = start - offset, so look for starts in (after + offset, upTo + offset].
            var from = after + offset;
            var to = upTo + offset + TimeSpan.FromTicks(1);
            foreach (var occ in RecurrenceExpander.Expand(item, from, to))
            {
                if (occ.Start > from && occ.Start < to)
                    due.Add(occ);
            }
        }

        return due.OrderBy(o => o.AlarmTime).ToList();
    }
}
