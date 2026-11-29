using LcarsHome.Core.Data;
using LcarsHome.Core.HomeAssistant;
using LcarsHome.Core.Sync;

namespace LcarsHome.Gluon;

/// <summary>Screens that show synced data and can reload it when Home Assistant changed something.</summary>
public interface IHomeAssistantRefresh
{
    void RefreshFromHomeAssistant();
}

/// <summary>
/// Couples LCARS to Home Assistant when Settings.cfg has homeassistant.url and homeassistant.token:
/// syncs every homeassistant.interval seconds (30 by default) and shortly after every change made here.
/// </summary>
public sealed class HomeAssistantLink
{
    private readonly HaSync sync;
    private readonly GTimer interval;
    private readonly GTimer soon = new(1500);
    private string? lastLoggedError;

    public HaSyncOptions Options => sync.Options;
    public DateTime? LastSuccess => sync.LastSuccess;
    public string? LastError => sync.LastError;

    private HomeAssistantLink(HaSync sync, int seconds)
    {
        this.sync = sync;
        interval = new GTimer(seconds * 1000);
        interval.Tick += (_, _) => _ = RunAsync();
        soon.Tick += (_, _) => { soon.Stop(); _ = RunAsync(); };
    }

    public static HomeAssistantLink? FromSettings(IReadOnlyDictionary<string, string> settings, LcarsDatabase db)
    {
        string Get(string key) => settings.TryGetValue(key, out var v) ? v.Trim() : "";
        var url = Get("homeassistant.url");
        var token = Get("homeassistant.token");
        if (url.Length == 0 || token.Length == 0)
            return null;

        var options = new HaSyncOptions
        {
            NotesEntity = Get("homeassistant.notes"),
            GroceriesEntities = [Get("homeassistant.groceries1"), Get("homeassistant.groceries2"), Get("homeassistant.groceries3")],
        };

        // homeassistant.agenda: the calendar new appointments go to.
        // homeassistant.calendars: "calendar.a:pascal, calendar.b:marlies, calendar.c" (shown; colour optional).
        var write = Get("homeassistant.agenda");
        var colors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        if (write.Length > 0)
            order.Add(write);
        foreach (var part in Get("homeassistant.calendars").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = part.Split(':', 2, StringSplitOptions.TrimEntries);
            if (kv[0].Length == 0)
                continue;
            if (!order.Contains(kv[0], StringComparer.OrdinalIgnoreCase))
                order.Add(kv[0]);
            if (kv.Length == 2)
                colors[kv[0]] = (int)ParseColor(kv[1]);
        }
        foreach (var cal in order)
        {
            options.Calendars.Add(new AgendaCalendar(cal,
                colors.TryGetValue(cal, out var c) ? c : (int)ColorIndex.WindowText,
                string.Equals(cal, write, StringComparison.OrdinalIgnoreCase)));
        }

        var seconds = int.TryParse(Get("homeassistant.interval"), out var s) ? Math.Clamp(s, 5, 3600) : 30;
        return new HomeAssistantLink(new HaSync(new HaClient(url, token), db, options), seconds);
    }

    /// <summary>The colours of the agenda item screen, by the names of the original.</summary>
    public static ColorIndex ParseColor(string name) => name.Trim().ToLowerInvariant() switch
    {
        "pascal" => ColorIndex.ControlColorPascal,
        "marlies" => ColorIndex.ControlColorMarlies,
        "both" or "samen" or "beide" => ColorIndex.ControlColorAffirmative,
        _ => Enum.TryParse<ColorIndex>(name.Trim(), true, out var c) ? c : ColorIndex.WindowText,
    };

    public void Start()
    {
        stopped = false;
        interval.Start();
        _ = RunAsync();
    }

    /// <summary>Stops syncing (the settings changed and a new link takes over).</summary>
    public void Stop()
    {
        stopped = true;
        interval.Stop();
        soon.Stop();
    }

    private bool stopped;

    /// <summary>Called after a change here: syncs in a moment (several quick changes go together).</summary>
    public void RequestSync()
    {
        soon.Stop();
        soon.Start();
    }

    private async Task RunAsync()
    {
        if (stopped)
            return;
        SyncResult? result;
        try
        {
            result = await sync.SyncAsync();
        }
        catch (Exception e)
        {
            // Never let the sync take the screens down.
            GluonApp.WriteLogLine("Home Assistant sync failed: " + e);
            return;
        }
        if (result == null)
            return;

        var error = result.Errors.Count > 0 ? string.Join("; ", result.Errors) : null;
        if (error != lastLoggedError)
        {
            GluonApp.WriteLogLine(error == null ? "Home Assistant sync OK" : "Home Assistant: " + error);
            lastLoggedError = error;
        }

        if (result.LocalChanges > 0 && GluonApp.MainWindow is MainWindow w)
            w.HomeAssistantChanged();
    }
}
