using LcarsHome.Core.Agenda;
using LcarsHome.Core.Models;

namespace LcarsHome.Core.Tests;

public class AlarmTests
{
    [Fact]
    public void FiresOnceInWindowContainingAlarmTime()
    {
        var item = new AgendaItem { Description = "Dentist", Start = new DateTime(2026, 6, 1, 10, 0, 0), Duration = TimeSpan.FromHours(1), AlarmMinutesBefore = 15 };
        var alarmAt = new DateTime(2026, 6, 1, 9, 45, 0);

        Assert.Empty(AlarmScheduler.DueAlarms(new[] { item }, alarmAt.AddMinutes(-2), alarmAt.AddMinutes(-1)));
        Assert.Single(AlarmScheduler.DueAlarms(new[] { item }, alarmAt.AddSeconds(-15), alarmAt));
        // Next window must not fire again.
        Assert.Empty(AlarmScheduler.DueAlarms(new[] { item }, alarmAt, alarmAt.AddSeconds(15)));
    }

    [Fact]
    public void RecurringAlarmFiresEachWeek()
    {
        var item = new AgendaItem { Description = "Trash", Start = new DateTime(2026, 1, 5, 7, 0, 0), Duration = TimeSpan.Zero, Recurrence = Recurrence.Weekly, AlarmMinutesBefore = 0 };
        var due = AlarmScheduler.DueAlarms(new[] { item }, new DateTime(2026, 11, 30, 6, 59, 0), new DateTime(2026, 11, 30, 7, 0, 0));
        Assert.Single(due);
    }

    [Fact]
    public void ItemsWithoutAlarmNeverFire()
    {
        var item = new AgendaItem { Start = new DateTime(2026, 6, 1, 10, 0, 0), Duration = TimeSpan.FromHours(1) };
        Assert.Empty(AlarmScheduler.DueAlarms(new[] { item }, new DateTime(2026, 6, 1), new DateTime(2026, 6, 2)));
    }
}
