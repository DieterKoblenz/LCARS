using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LcarsHome.Gluon;

/// <summary>
/// Ported from Main/PowerManager.cs. Keeps the computer and screen awake while media plays, and
/// can put the computer to sleep or shut it down at night like the original's power scripts did
/// (Settings.cfg: power.time = "00:00"; power.action = "sleep" or "shutdown"; off when not set).
/// </summary>
public sealed class PowerManager
{
    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
    private const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x1, ES_DISPLAY_REQUIRED = 0x2;

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    // This keeps track of requests to keep the computer from going to sleep (power save mode)
    private int keepawake;
    private DateTime lastaction = DateTime.MinValue;

    private static string Action => GluonApp.Setting("power.action", "").Trim().ToLowerInvariant();
    private static TimeSpan? SleepTime => TimeSpan.TryParse(GluonApp.Setting("power.time", ""), out var t) ? t : null;

    // This disables the ability to go into power save
    public void DisablePowerSave()
    {
        keepawake++;
        if (keepawake == 1)
            SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);
    }

    // This enables the ability to go into power save
    public void EnablePowerSave()
    {
        keepawake--;
        if (keepawake <= 0)
        {
            keepawake = 0;
            SetThreadExecutionState(ES_CONTINUOUS);
        }
    }

    // This checks if it is the time of the day to go to sleep
    public bool IsSleepTime()
    {
        if (SleepTime is not TimeSpan t || (Action != "sleep" && Action != "shutdown"))
            return false;
        var now = DateTime.Now;
        return now.Hour == t.Hours && now.Minute == t.Minutes;
    }

    // This is called every few seconds to process automatic sleep control
    public void Process()
    {
        if (keepawake > 0 || !IsSleepTime() || DateTime.Now - lastaction < TimeSpan.FromMinutes(2))
            return;
        lastaction = DateTime.Now;
        GluonApp.WriteLogLine("Power: " + Action + " (power.time reached)");
        try
        {
            if (Action == "shutdown")
                Process_("shutdown", "/s /t 30 /c \"LCARS: shutting down for the night\"");
            else
                SetSuspendState(false, false, false);
        }
        catch (Exception e)
        {
            GluonApp.WriteLogLine("Power action failed: " + e.Message);
        }
    }

    private static void Process_(string file, string args) =>
        System.Diagnostics.Process.Start(new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false });
}
