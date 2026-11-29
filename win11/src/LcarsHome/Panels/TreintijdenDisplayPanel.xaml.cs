#nullable disable
using System.Net.Http;
using LcarsHome.Core.Trains;
using LcarsHome.Gluon;

namespace LcarsHome.Panels;

// Ported from Environment/TreintijdenDisplayPanel.cs. The original scraped the ns.nl departures
// page; this asks the NS Reisinformatie API instead (Settings.cfg: ns.key, ns.station, ns.walk).
public partial class TreintijdenDisplayPanel
{
    private static int WALK_MINUTES => int.TryParse(GluonApp.Setting("ns.walk", ""), out var v) ? v : 6;
    private static string STATION => GluonApp.Setting("ns.station", "");
    private static string KEY => GluonApp.Setting("ns.key", "");

    // Note that the QUICK delay, when multiplied by 2, never reaches the NORMAL delay exactly,
    // so that the delay is further increased and not reset to the QUICK delay again (see HandleFail)
    private const int NORMAL_UPDATE_DELAY = 20000;
    private const int QUICK_UPDATE_DELAY = 6000;
    private const int MAX_UPDATE_DELAY = 600000;

    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };

    private int nextupdatedelay;
    private List<NsDeparture> departures;
    private int responsebytes;
    private bool updating;
    private DisplayButton[,] items;

    // Constructor
    public TreintijdenDisplayPanel()
    {
        InitializeGluon();
        nextupdatedelay = QUICK_UPDATE_DELAY;

        // Make array: 10 rows, 6 columns
        items = new DisplayButton[10, 6];
        items[0, 0] = time0; items[0, 1] = delay0; items[0, 2] = direction0; items[0, 3] = spoor0; items[0, 4] = type0; items[0, 5] = warning0;
        items[1, 0] = time1; items[1, 1] = delay1; items[1, 2] = direction1; items[1, 3] = spoor1; items[1, 4] = type1; items[1, 5] = warning1;
        items[2, 0] = time2; items[2, 1] = delay2; items[2, 2] = direction2; items[2, 3] = spoor2; items[2, 4] = type2; items[2, 5] = warning2;
        items[3, 0] = time3; items[3, 1] = delay3; items[3, 2] = direction3; items[3, 3] = spoor3; items[3, 4] = type3; items[3, 5] = warning3;
        items[4, 0] = time4; items[4, 1] = delay4; items[4, 2] = direction4; items[4, 3] = spoor4; items[4, 4] = type4; items[4, 5] = warning4;
        items[5, 0] = time5; items[5, 1] = delay5; items[5, 2] = direction5; items[5, 3] = spoor5; items[5, 4] = type5; items[5, 5] = warning5;
        items[6, 0] = time6; items[6, 1] = delay6; items[6, 2] = direction6; items[6, 3] = spoor6; items[6, 4] = type6; items[6, 5] = warning6;
        items[7, 0] = time7; items[7, 1] = delay7; items[7, 2] = direction7; items[7, 3] = spoor7; items[7, 4] = type7; items[7, 5] = warning7;
        items[8, 0] = time8; items[8, 1] = delay8; items[8, 2] = direction8; items[8, 3] = spoor8; items[8, 4] = type8; items[8, 5] = warning8;
        items[9, 0] = time9; items[9, 1] = delay9; items[9, 2] = direction9; items[9, 3] = spoor9; items[9, 4] = type9; items[9, 5] = warning9;
    }

    /// <summary>True when Settings.cfg has an NS key and station, so the overview enables the NS button.</summary>
    public static bool Configured => KEY.Length > 0 && STATION.Length > 0;

    // Setup colors
    public override void SetupColors(ColorPalette c)
    {
        base.SetupColors(c);
    }

    // This performs a new request
    public async void RefreshList()
    {
        updatetimer.Stop();
        if (updating)
            return;
        updating = true;
        try
        {
            if (!Configured)
                throw new InvalidOperationException("ns.key or ns.station missing in Settings.cfg");
            var (list, bytes) = await NsDepartures.FetchAsync(http, KEY, STATION);
            departures = list;
            responsebytes = bytes;
            lasterror = list.Count == 0 ? "NS sends no trains for station " + STATION.ToUpperInvariant() : null;

            // 20 sec delay until next update
            nextupdatedelay = NORMAL_UPDATE_DELAY;
        }
        catch (Exception e)
        {
            lasterror = ErrorText(e);
            HandleFail("Failed to receive treintijden. " + e.GetType().Name + ": " + e.Message);
        }
        updating = false;
        UpdateComplete();
    }

    /// <summary>NS calls buses that replace a train "Snelbus ipv trein", "Stopbus ipv trein", "Bus ipv trein"...</summary>
    public static bool IsReplacementBus(string category)
    {
        var c = (category ?? "").Trim().ToLowerInvariant();
        return c.Contains("bus") && (c.Contains("ipv") || c.Contains("i.p.v") || c.Contains("in plaats") || c.StartsWith("snelbus") || c.StartsWith("stopbus") || c == "bus");
    }

    // Why there are no trains, shown on the screen (the original only logged it)
    private string lasterror;

    private static string ErrorText(Exception e)
    {
        var m = e.Message;
        if (!Configured)
            return "Set the NS API key and station on the settings screen";
        if (m.Contains(" 401") || m.Contains(" 403"))
            return "NS refuses the API key (check it on apiportal.ns.nl, product Ns-App)";
        if (m.Contains(" 400") || m.Contains(" 404"))
            return "NS doesn't know station " + STATION.ToUpperInvariant();
        if (m.Contains(" 429"))
            return "Too many requests to NS, trying again later";
        if (e is TaskCanceledException)
            return "NS doesn't answer (timeout)";
        return "NS: " + (m.Length > 120 ? m.Substring(0, 120) : m);
    }

    // This handles failures
    private void HandleFail(string message)
    {
        GluonApp.WriteLogLine(message);

        // First error after success?
        if (nextupdatedelay == NORMAL_UPDATE_DELAY)
        {
            // Try again earlier
            nextupdatedelay = QUICK_UPDATE_DELAY;
        }
        else
        {
            // Increase the delay
            nextupdatedelay = nextupdatedelay * 2;

            // Limit delay to 10 min
            if (nextupdatedelay > MAX_UPDATE_DELAY)
                nextupdatedelay = MAX_UPDATE_DELAY;
        }
    }

    // This is called when an update completes
    private void UpdateComplete()
    {
        try
        {
            // Size label, totally useless, purely decorative
            float xmllen = responsebytes * 13.117f;
            sizelabel.Text = xmllen.ToString("0 . 000 B");

            // Determine current time plus walk time to compare with
            DateTime now = DateTime.Now;
            titlelabel.Text = now.Hour + ":" + now.Minute.ToString("00");
            DateTime statstime = now.AddMinutes(WALK_MINUTES);

            // Trains that already left are of no use
            var list = (departures ?? new List<NsDeparture>()).Where(d => d.Actual >= now.AddMinutes(-1)).ToList();

            for (int i = 0; i < items.GetLength(0); i++)
            {
                if (i < list.Count)
                {
                    var d = list[i];
                    string warning = "";
                    bool warningserious = false;

                    // Show all cells in normal state
                    for (int c = 0; c < items.GetLength(1); c++)
                    {
                        items[i, c].StopInfoFlash();
                        items[i, c].StopWarningFlash();
                    }

                    // Time and delay
                    items[i, 0].Text = d.Planned.Hour + ":" + d.Planned.Minute.ToString("00");
                    items[i, 1].Text = d.DelayMinutes > 0 ? "+ " + d.DelayMinutes : "";
                    if (d.DelayMinutes > 0)
                        items[i, 1].StartWarningFlash();
                    items[i, 0].Visible = true;
                    items[i, 1].Visible = true;

                    // Can't make it anymore when walking there now
                    if (d.Actual < statstime)
                        items[i, 0].StartInfoFlash();

                    // Direction
                    items[i, 2].Text = d.Direction;
                    items[i, 2].Visible = true;

                    // Spoor (flashes when changed)
                    items[i, 3].Text = d.Track;
                    items[i, 3].Visible = true;
                    if (d.TrackChanged)
                        items[i, 3].StartWarningFlash();

                    // Type
                    string type = d.Category;

                    // A bus instead of the train ("Snelbus ipv trein", "Stopbus ipv trein"): the type
                    // says Bus and the details flash red with what NS says.
                    bool replacementbus = IsReplacementBus(type);
                    if (replacementbus)
                    {
                        warning = type.Trim();
                        type = "Bus";
                    }

                    if (d.Cancelled)
                    {
                        warning = "Rijdt vandaag niet";
                        warningserious = true;

                        // Make the entire row flash
                        for (int c = 0; c < items.GetLength(1); c++)
                            items[i, c].StartWarningFlash();
                    }
                    else if (d.Messages.Count > 0 || replacementbus)
                    {
                        var parts = d.Messages.Select(m => m.Text).Where(t => !string.Equals(t.Trim(), warning, StringComparison.OrdinalIgnoreCase));
                        warning = Tools.StripExcessiveWhitespace(string.Join(", ", (replacementbus ? new[] { warning } : Array.Empty<string>()).Concat(parts)));
                        warningserious = replacementbus || d.Messages.Any(m => m.Serious);
                        if (!replacementbus && warning.StartsWith("extra", StringComparison.InvariantCultureIgnoreCase))
                            warningserious = false;
                    }
                    items[i, 4].Text = type.Trim();
                    items[i, 4].FontPt = type.Trim().Length > 11 ? smallfontexample.FontPt : direction0.FontPt;
                    items[i, 4].InvalidateVisual();
                    items[i, 4].Visible = true;
                    if (replacementbus)
                        items[i, 4].StartWarningFlash();

                    // Determine row color
                    ColorIndex rowcolor = ColorIndex.ControlNormal;
                    if (type.StartsWith("Sneltrein"))
                        rowcolor = ColorIndex.ControlColor3;
                    else if (type.StartsWith("Stoptrein"))
                        rowcolor = ColorIndex.ControlColor4;
                    else if (type.StartsWith("Sprinter"))
                        rowcolor = ColorIndex.ControlColor4;

                    // Give the entire row a color
                    for (int c = 0; c < items.GetLength(1); c++)
                    {
                        items[i, c].ColorNormal = rowcolor;
                        items[i, c].SetupColors(GluonApp.Colors);
                    }

                    // Any warning to show?
                    if (warning.Length > 0)
                    {
                        items[i, 5].FontPt = warning.Length < 20 ? direction0.FontPt : smallfontexample.FontPt;
                        items[i, 5].Text = warning;
                        items[i, 5].InvalidateVisual();
                        if (warningserious)
                            items[i, 5].StartWarningFlash();
                        else
                            items[i, 5].StartInfoFlash();
                        items[i, 5].Visible = true;
                    }
                    else
                    {
                        items[i, 5].Visible = false;
                    }
                }
                else
                {
                    // No more items, so hide these cells
                    for (int c = 0; c < items.GetLength(1); c++)
                    {
                        items[i, c].StopInfoFlash();
                        items[i, c].StopWarningFlash();
                        items[i, c].Visible = false;
                    }
                }
            }

            // No trains: say why in the first row
            if (list.Count == 0 && !string.IsNullOrEmpty(lasterror))
            {
                items[0, 2].Text = "No train times";
                items[0, 2].Visible = true;
                items[0, 5].FontPt = smallfontexample.FontPt;
                items[0, 5].Text = lasterror;
                items[0, 5].InvalidateVisual();
                items[0, 5].StartWarningFlash();
                items[0, 5].Visible = true;
            }
        }
        catch (Exception e)
        {
            HandleFail("Failed to update treintijden. " + e.GetType().Name + ": " + e.Message);
        }

        // Start timer for next update
        updatetimer.Interval = nextupdatedelay;
        updatetimer.Start();
    }

    /// <summary>Example departures for the smoke test screenshots.</summary>
    public void ShowExample(List<NsDeparture> list)
    {
        departures = list;
        responsebytes = 1421;
        UpdateComplete();
        updatetimer.Stop();
    }

    // When panel is shown
    public override void OnShow()
    {
        base.OnShow();
    }

    // When panel is hidden
    public override void OnHide()
    {
        base.OnHide();
    }

    // Back to overview
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }

    // Update!
    private void updatetimer_Tick(object sender, EventArgs e)
    {
        RefreshList();
    }
}
