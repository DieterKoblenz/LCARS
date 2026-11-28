using System.Windows.Threading;
using LcarsHome.Core.Agenda;
using LcarsHome.Core.Models;

namespace LcarsHome.Services;

/// <summary>Checks agenda alarms every few seconds and raises <see cref="AlarmDue"/>.</summary>
public sealed class AlarmMonitor
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(10) };
    private DateTime lastCheck = DateTime.Now;

    public event Action<AgendaOccurrence>? AlarmDue;

    public AlarmMonitor() => timer.Tick += (_, _) => Check();

    public void Start() => timer.Start();

    private void Check()
    {
        var now = DateTime.Now;
        // If the PC slept, don't replay a pile of stale alarms; only the last few minutes count.
        var after = lastCheck < now.AddMinutes(-5) ? now.AddMinutes(-5) : lastCheck;
        lastCheck = now;
        try
        {
            foreach (var occ in AlarmScheduler.DueAlarms(AppServices.Agenda.GetAll(), after, now))
                AlarmDue?.Invoke(occ);
        }
        catch (Exception)
        {
            // Database briefly unavailable; try again next tick.
        }
    }
}
