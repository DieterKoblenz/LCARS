using System.Windows.Threading;

namespace LcarsHome.Gluon;

/// <summary>A WinForms-style timer (Interval in ms, Start/Stop, Tick) on the WPF dispatcher.</summary>
public sealed class GTimer
{
    private readonly DispatcherTimer timer;

    public event EventHandler? Tick;

    public GTimer(int interval)
    {
        timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(Math.Max(1, interval)) };
        timer.Tick += (s, e) => Tick?.Invoke(this, e);
    }

    public int Interval
    {
        get => (int)timer.Interval.TotalMilliseconds;
        set => timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, value));
    }

    public bool Enabled
    {
        get => timer.IsEnabled;
        set { if (value) Start(); else Stop(); }
    }

    public void Start() => timer.Start();
    public void Stop() => timer.Stop();
}
