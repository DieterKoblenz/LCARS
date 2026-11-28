namespace LcarsHome.Core.Models;

public enum Recurrence
{
    None = 0,
    Weekly = 1,
    Monthly = 2,
    Annually = 3,
}

/// <summary>An appointment as stored in the database. Recurring items are expanded into occurrences.</summary>
public sealed class AgendaItem
{
    public long Id { get; set; }
    public string Description { get; set; } = "";
    public DateTime Start { get; set; }
    public TimeSpan Duration { get; set; }
    public Recurrence Recurrence { get; set; }

    /// <summary>Minutes before the start the alarm goes off, or null for no alarm.</summary>
    public int? AlarmMinutesBefore { get; set; }

    /// <summary>Index into the LCARS colour palette.</summary>
    public int ColorIndex { get; set; }

    /// <summary>
    /// Annual items show how many years it has been. Off for series from Home Assistant whose
    /// first occurrence LCARS doesn't know.
    /// </summary>
    public bool CountYears { get; set; } = true;

    public AgendaItem Clone() => (AgendaItem)MemberwiseClone();
}

/// <summary>A single concrete occurrence of an agenda item.</summary>
public sealed record AgendaOccurrence(AgendaItem Item, DateTime Start, int Recursions)
{
    public DateTime End => Start + Item.Duration;

    /// <summary>
    /// Annually recurring items (birthdays, anniversaries) show how many years it has been,
    /// as the original Gluon software did.
    /// </summary>
    public string DisplayText =>
        Item.Recurrence == Recurrence.Annually && Item.CountYears && Recursions > 0
            ? $"{Item.Description} - {Recursions}"
            : Item.Description;

    public DateTime? AlarmTime =>
        Item.AlarmMinutesBefore is int m ? Start.AddMinutes(-m) : null;
}
