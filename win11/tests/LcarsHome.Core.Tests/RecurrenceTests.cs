using LcarsHome.Core.Agenda;
using LcarsHome.Core.Models;

namespace LcarsHome.Core.Tests;

public class RecurrenceTests
{
    private static AgendaItem Item(DateTime start, Recurrence r, double hours = 1, string d = "x") =>
        new() { Description = d, Start = start, Duration = TimeSpan.FromHours(hours), Recurrence = r };

    [Fact]
    public void NonRecurring_IncludedOnlyWhenOverlapping()
    {
        var item = Item(new DateTime(2026, 3, 10, 9, 0, 0), Recurrence.None);
        Assert.Single(RecurrenceExpander.Expand(item, new DateTime(2026, 3, 10), new DateTime(2026, 3, 11)));
        Assert.Empty(RecurrenceExpander.Expand(item, new DateTime(2026, 3, 11), new DateTime(2026, 3, 12)));
        // Range starting halfway through the appointment still includes it.
        Assert.Single(RecurrenceExpander.Expand(item, new DateTime(2026, 3, 10, 9, 30, 0), new DateTime(2026, 3, 11)));
    }

    [Fact]
    public void Weekly_ProducesOnePerWeek()
    {
        var item = Item(new DateTime(2020, 1, 6, 18, 0, 0), Recurrence.Weekly); // a Monday
        var occ = RecurrenceExpander.Expand(item, new DateTime(2026, 11, 1), new DateTime(2026, 12, 1)).ToList();
        Assert.Equal(5, occ.Count);
        Assert.All(occ, o => Assert.Equal(DayOfWeek.Monday, o.Start.DayOfWeek));
        Assert.All(occ, o => Assert.Equal(18, o.Start.Hour));
        Assert.Equal(new DateTime(2026, 11, 2, 18, 0, 0), occ[0].Start);
    }

    [Fact]
    public void Monthly_ClampsShortMonthsWithoutDrift()
    {
        var item = Item(new DateTime(2026, 1, 31, 12, 0, 0), Recurrence.Monthly);
        var occ = RecurrenceExpander.Expand(item, new DateTime(2026, 1, 1), new DateTime(2026, 5, 1)).Select(o => o.Start.Day).ToList();
        Assert.Equal(new[] { 31, 28, 31, 30 }, occ);
    }

    [Fact]
    public void Annually_ReportsYearsInDisplayText()
    {
        var item = Item(new DateTime(1980, 6, 15), Recurrence.Annually, hours: 24, d: "Birthday");
        var occ = Assert.Single(RecurrenceExpander.Expand(item, new DateTime(2026, 6, 1), new DateTime(2026, 7, 1)));
        Assert.Equal(46, occ.Recursions);
        Assert.Equal("Birthday - 46", occ.DisplayText);
    }

    [Fact]
    public void Recurring_NotBeforeFirstStart()
    {
        var item = Item(new DateTime(2026, 6, 1), Recurrence.Weekly);
        Assert.Empty(RecurrenceExpander.Expand(item, new DateTime(2026, 5, 1), new DateTime(2026, 6, 1)));
    }

    [Fact]
    public void ZeroDuration_IncludedAtRangeStart()
    {
        var item = Item(new DateTime(2026, 6, 1), Recurrence.None, hours: 0);
        Assert.Single(RecurrenceExpander.Expand(item, new DateTime(2026, 6, 1), new DateTime(2026, 6, 2)));
    }

    [Fact]
    public void ExpandAll_SortsByStart()
    {
        var a = Item(new DateTime(2026, 6, 2, 10, 0, 0), Recurrence.None, d: "b");
        var b = Item(new DateTime(2026, 6, 2, 8, 0, 0), Recurrence.None, d: "a");
        var all = RecurrenceExpander.ExpandAll(new[] { a, b }, new DateTime(2026, 6, 1), new DateTime(2026, 6, 3));
        Assert.Equal(new[] { "a", "b" }, all.Select(o => o.Item.Description));
    }
}
