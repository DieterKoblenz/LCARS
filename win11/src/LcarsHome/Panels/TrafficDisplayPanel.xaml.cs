#nullable disable
using System.Globalization;
using System.Net.Http;
using LcarsHome.Core.HomeAssistant;
using LcarsHome.Core.Traffic;
using LcarsHome.Gluon;

namespace LcarsHome.Panels;

/// <summary>
/// Traffic (not in the original): travel time, distance, arrival time and traffic jams for up to four
/// routes, from Home Assistant's Waze Travel Time sensors (Settings: traffic.route1..4 and traffic.name1..4).
/// A jam is a travel time well above normal; normal comes from the sensor's history of the last week.
/// Touching a route shows it on the map.
/// </summary>
public partial class TrafficDisplayPanel
{
    public const int NUM_ROUTES = 4;

    private const int NORMAL_UPDATE_DELAY = 60000;
    private const int QUICK_UPDATE_DELAY = 15000;
    private const int MAX_UPDATE_DELAY = 600000;

    private readonly GTimer updatetimer = new(NORMAL_UPDATE_DELAY);
    private readonly GTimer clocktimer = new(1000);
    private readonly DisplayButton[] times, delays, names, distances, arrivals, statuses, normals, vias;
    private readonly DisplayLabel[] updates;

    private HaClient ha;
    private string haaddress;
    private List<TravelReport> reports = new();
    private string lasterror;
    private bool updating;
    private bool example;
    private int nextupdatedelay = NORMAL_UPDATE_DELAY;
    private DateTime lastupdate = DateTime.MinValue;

    /// <summary>The routes in Settings.cfg: the Waze sensor and the name shown for it.</summary>
    public static List<(string entity, string name)> Routes
    {
        get
        {
            var list = new List<(string, string)>();
            for (int i = 1; i <= NUM_ROUTES; i++)
            {
                var entity = GluonApp.Setting("traffic.route" + i, "").Trim();
                if (entity.Length > 0)
                    list.Add((entity, GluonApp.Setting("traffic.name" + i, DefaultName(i)).Trim()));
            }
            return list;
        }
    }

    public static string DefaultName(int route) => route switch { 1 => "To Work", 2 => "Back Home", _ => "" };

    private static double JamMinutes =>
        double.TryParse(GluonApp.Setting("traffic.jamminutes", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var m) && m > 0
            ? m : TravelTimes.DefaultJamMinutes;

    // Constructor
    public TrafficDisplayPanel()
    {
        InitializeComponent();
        times = [time0, time1, time2, time3];
        delays = [delay0, delay1, delay2, delay3];
        names = [name0, name1, name2, name3];
        distances = [distance0, distance1, distance2, distance3];
        arrivals = [arrive0, arrive1, arrive2, arrive3];
        statuses = [status0, status1, status2, status3];
        normals = [normal0, normal1, normal2, normal3];
        vias = [via0, via1, via2, via3];
        updates = [updated0, updated1, updated2, updated3];

        for (int i = 0; i < NUM_ROUTES; i++)
        {
            int route = i;
            names[i].Click += (_, _) => ShowOnMap(route);
        }

        updatetimer.Tick += (_, _) => RefreshList();
        clocktimer.Tick += (_, _) => UpdateClock();
        UpdateClock();
    }

    /// <summary>Loads the travel times again (and every minute after that).</summary>
    public async void RefreshList()
    {
        updatetimer.Stop();
        if (updating || example)
            return;
        updating = true;
        try
        {
            var routes = Routes;
            if (routes.Count == 0)
                throw new InvalidOperationException("Set the Waze travel time sensors on the settings screen (Traffic)");
            var client = Client() ?? throw new InvalidOperationException("Couple Home Assistant on the settings screen to see the traffic");

            var now = DateTime.Now;
            var list = new List<TravelReport>();
            foreach (var (entity, name) in routes)
            {
                try
                {
                    list.Add(await TravelTimes.FetchAsync(client, entity, name, now));
                }
                catch (Exception e) when (e is HaException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
                {
                    list.Add(new TravelReport(new TravelRoute(entity, name, null, null, "", "", "", null), null, ErrorText(e)));
                }
            }
            reports = list;
            lastupdate = now;
            lasterror = null;
            if (list.All(r => r.Error != null))
                HandleFail("Failed to receive travel times: " + list[0].Error);
            else
                nextupdatedelay = NORMAL_UPDATE_DELAY;
        }
        catch (Exception e)
        {
            reports = new();
            lasterror = e is InvalidOperationException ? e.Message : ErrorText(e);
            HandleFail("Failed to receive travel times. " + e.GetType().Name + ": " + e.Message);
        }
        updating = false;
        UpdateComplete();
        updatetimer.Interval = nextupdatedelay;
        updatetimer.Start();
    }

    /// <summary>The settings changed: couple again and reload.</summary>
    public void ApplySettings()
    {
        example = false;
        RefreshList();
    }

    // One Home Assistant client, made again when the address or token changes
    private HaClient Client()
    {
        var url = GluonApp.Setting("homeassistant.url", "").Trim();
        var token = GluonApp.Setting("homeassistant.token", "").Trim();
        if (url.Length == 0 || token.Length == 0)
            return null;
        if (ha == null || haaddress != url + "\n" + token)
        {
            ha?.Dispose();
            ha = new HaClient(url, token);
            haaddress = url + "\n" + token;
        }
        return ha;
    }

    private static string ErrorText(Exception e)
    {
        var m = e.Message;
        if (m.Contains(" 401") || m.Contains(" 403"))
            return "Home Assistant refuses the token";
        if (e is TaskCanceledException)
            return "Home Assistant doesn't answer (timeout)";
        if (e is HttpRequestException)
            return "Can't reach Home Assistant";
        return m.Length > 120 ? m.Substring(0, 120) : m;
    }

    // As on the NS screen: try again soon after the first failure, then less and less often
    private void HandleFail(string message)
    {
        GluonApp.WriteLogLine(message);
        if (nextupdatedelay == NORMAL_UPDATE_DELAY)
            nextupdatedelay = QUICK_UPDATE_DELAY;
        else
            nextupdatedelay = Math.Min(nextupdatedelay * 2, MAX_UPDATE_DELAY);
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        titlelabel.Text = now.Hour + ":" + now.Minute.ToString("00");
    }

    private static string Minutes(double m) => Math.Round(m).ToString("0", CultureInfo.InvariantCulture) + " min";

    // Shows the reports
    private void UpdateComplete()
    {
        try
        {
            UpdateClock();
            var now = DateTime.Now;
            double jam = JamMinutes;
            int jams = 0;

            for (int i = 0; i < NUM_ROUTES; i++)
            {
                foreach (var c in Row(i))
                {
                    c.StopInfoFlash();
                    c.StopWarningFlash();
                    c.Visible = false;
                }
                updates[i].Visible = false;
                if (i >= reports.Count)
                    continue;

                var r = reports[i];
                var route = r.Route;
                var level = r.Level(jam);

                names[i].Text = route.Name.Length > 0 ? route.Name : route.EntityId;
                names[i].Clickable = route.MapAddress != null;
                names[i].Visible = true;

                if (r.Error != null || route.Minutes == null)
                {
                    statuses[i].Text = r.Error ?? "No travel time";
                    statuses[i].FontPt = 18;
                    statuses[i].Visible = true;
                    statuses[i].StartWarningFlash();
                    SetRowColor(i, ColorIndex.ControlNormal);
                    continue;
                }

                times[i].Text = Minutes(route.Minutes.Value);
                times[i].Visible = true;

                var delay = r.DelayMinutes ?? 0;
                delays[i].Text = Math.Round(delay) >= 1 ? "+ " + Math.Round(delay).ToString("0", CultureInfo.InvariantCulture) : "";
                delays[i].Visible = true;

                distances[i].Text = route.Distance is double km ? km.ToString("0.0", CultureInfo.InvariantCulture) + " km" : "";
                distances[i].Visible = true;

                var arrive = r.ArrivalFrom(now)!.Value;
                arrivals[i].Text = arrive.Hour + ":" + arrive.Minute.ToString("00");
                arrivals[i].Visible = true;

                statuses[i].FontPt = 24;
                statuses[i].Text = level switch
                {
                    TrafficLevel.Jam => "Traffic Jam",
                    TrafficLevel.Busy => "Busy",
                    TrafficLevel.Free => "Free Flow",
                    _ => "No Normal Yet",
                };
                statuses[i].Visible = true;

                normals[i].Text = r.NormalMinutes is double n ? "Normal " + Minutes(n) : "Normal ?";
                normals[i].Visible = true;

                vias[i].Text = route.Roads.Count > 0 ? "Via " + string.Join("  ·  ", route.Roads) : "";
                vias[i].Visible = route.Roads.Count > 0;

                updates[i].Text = route.Updated is DateTime u ? "Updated " + u.Hour + ":" + u.Minute.ToString("00") : "";
                updates[i].Visible = true;

                SetRowColor(i, level switch
                {
                    TrafficLevel.Jam => ColorIndex.ControlColor3,
                    TrafficLevel.Busy => ColorIndex.ControlColor3,
                    TrafficLevel.Free => ColorIndex.ControlColor4,
                    _ => ColorIndex.ControlNormal,
                });

                if (level == TrafficLevel.Jam)
                {
                    jams++;
                    statuses[i].StartWarningFlash();
                    delays[i].StartWarningFlash();
                }
                else if (level == TrafficLevel.Busy)
                {
                    statuses[i].StartInfoFlash();
                }
            }

            // Nothing to show: say why in the first row, as the NS screen does
            if (reports.Count == 0)
            {
                names[0].Text = "No travel times";
                names[0].Clickable = false;
                names[0].Visible = true;
                statuses[0].FontPt = 18;
                statuses[0].Text = lasterror ?? "Loading";
                statuses[0].Visible = true;
                statuses[0].StartWarningFlash();
                SetRowColor(0, ColorIndex.ControlNormal);
            }

            sizelabel.Text = reports.Count == 0 ? "TRAFFIC"
                : jams == 0 ? "NO TRAFFIC JAMS" : jams == 1 ? "1 TRAFFIC JAM" : jams + " TRAFFIC JAMS";
        }
        catch (Exception e)
        {
            GluonApp.WriteLogLine("Failed to update traffic. " + e.GetType().Name + ": " + e.Message);
        }
    }

    private DisplayButton[] Row(int i) => [times[i], delays[i], names[i], distances[i], arrivals[i], statuses[i], normals[i], vias[i]];

    private void SetRowColor(int i, ColorIndex color)
    {
        foreach (var b in Row(i))
        {
            b.ColorNormal = color;
            b.SetupColors(GluonApp.Colors);
            b.InvalidateVisual();
        }
    }

    // Touching a route shows it on the map in the browser
    private void ShowOnMap(int route)
    {
        if (route >= reports.Count || reports[route].Route.MapAddress is not string address)
            return;
        GluonApp.MainWindow.InternetPanel.ShowAddress(address);
        GluonApp.MainWindow.ShowTaggedPanel("internet");
    }

    /// <summary>Example routes for the smoke test screenshots.</summary>
    public void ShowExample(List<TravelReport> list)
    {
        example = true;
        updatetimer.Stop();
        reports = list;
        lastupdate = DateTime.Now;
        UpdateComplete();
    }

    // When panel is shown
    public override void OnShow()
    {
        clocktimer.Start();
        if (!example && DateTime.Now - lastupdate > TimeSpan.FromSeconds(30))
            RefreshList();
        else
            UpdateComplete();
        base.OnShow();
    }

    // When panel is hidden
    public override void OnHide()
    {
        clocktimer.Stop();
        base.OnHide();
    }

    // Back to overview
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }
}
