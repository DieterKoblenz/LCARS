#nullable disable
using System.Net.Http;
using System.Windows;
using System.Windows.Media.Imaging;
using LcarsHome.Core.Radar;
using LcarsHome.Radar;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Environment/BuienradarDisplayPanel.cs
public partial class BuienradarDisplayPanel
{
    // The original's loop.gif address no longer exists. Buienradar's current radar animation is
    // used instead; both addresses can be changed in Settings.cfg (buienradar.url, buienradar.rainurl).
    private const string ADDRESS = "https://image.buienradar.nl/2.0/image/animation/RadarMapRainNL?height=512&width=500&extension=gif&renderBackground=True&renderBranding=False&renderText=False";
    private const string RAIN_ADDRESS = "https://image.buienradar.nl/2.0/image/animation/RadarMapRainNL?height=512&width=500&extension=gif&renderBackground=False&renderBranding=False&renderText=False";
    private static readonly HttpClient http = CreateClient();

    // Note that the QUICK delay, when multiplied by 2, never reaches the NORMAL delay exactly,
    // so that the delay is further increased and not reset to the QUICK delay again (see HandleFail)
    private const int NORMAL_UPDATE_DELAY = 240000;
    private const int QUICK_UPDATE_DELAY = 25000;
    private const int MAX_UPDATE_DELAY = 1200000;
    private const int IMMEDIATE_UPDATE_DELAY = 5000;

    // Ugly adjustment to match our local clock with the image time
    private const int ADJUST_TIME_MINUTES = -6;

    // Home location in pixel coordinates on the radar image (Settings.cfg: buienradar.x, buienradar.y).
    // Without those it is worked out from the home coordinates (buienradar.lat/lon, Munstergeleen by default).
    // DEFAULT_X/Y is where the crosshair is drawn on the original screen.
    private const int DEFAULT_X = 235;
    private const int DEFAULT_Y = 338;
    public static (int x, int y) Location
    {
        get
        {
            var (px, py) = RadarProjection.ToPixel(GluonApp.HomeLat, GluonApp.HomeLon);
            return (int.TryParse(GluonApp.Setting("buienradar.x", ""), out var x) ? x : px,
                    int.TryParse(GluonApp.Setting("buienradar.y", ""), out var y) ? y : py);
        }
    }
    private static int LOCATION_X => Location.x;
    private static int LOCATION_Y => Location.y;
    private const int LOCATION_RADIUS = 2;

    // Minutes between frames (Settings.cfg: buienradar.frameminutes). The original loop used 10.
    private static int FRAME_MINUTES => int.TryParse(GluonApp.Setting("buienradar.frameminutes", ""), out var v) && v > 0 ? v : 5;

    private Task updatethread;
    private volatile bool updatefailed;
    private int nextupdatedelay;
    private BitmapSource[] images;
    private Point[] arrowlocations;
    private int imageindex;
    private DateTime firstimagetime;
    private string incomingtext = "";
    private string cleartext = "";
    private bool flashincoming;
    private bool flashclear;

    // Constructor
    public BuienradarDisplayPanel()
    {
        InitializeGluon();
        nextupdatedelay = 1;
        radar.TabIndex = 20;
        PlaceCrosshair();
    }

    // Setup colors
    public override void SetupColors(ColorPalette c)
    {
        base.SetupColors(c);
    }

    // Designer positions (left, top, width, height) of the crosshair parts, so it can be moved again
    // when the settings change.
    private Dictionary<GluonControl, (int left, int top, int width, int height)> crosshairdesign;

    // Moves the crosshair and its labels to the configured home location (not in the original,
    // where the location was fixed). Settings.cfg: buienradar.x/y, buienradar.name/lat/lon.
    private void PlaceCrosshair()
    {
        GluonControl[] parts = { panel1, panel2, panel3, displayFrame1, displayArrow1, displayArrow2, displayArrow4, displayLabel3, displayLabel4, displayLabel5 };
        if (crosshairdesign == null)
        {
            crosshairdesign = new();
            foreach (var c in parts)
                crosshairdesign[c] = (c.Left, c.Top, c.W, c.H);
            designname = displayLabel3.Text;
            designlat = displayLabel4.Text;
            designlon = displayLabel5.Text;
        }
        foreach (var c in parts)
        {
            var d = crosshairdesign[c];
            c.Left = d.left; c.Top = d.top; c.W = d.width; c.H = d.height;
        }

        int dx = Math.Clamp(LOCATION_X, 0, 499) - DEFAULT_X;
        int dy = Math.Clamp(LOCATION_Y, 0, 511) - DEFAULT_Y;
        if (dx != 0 || dy != 0)
        {
            // Horizontal line (left and right part) and its arrow
            panel1.Top += dy;
            panel1.Width = Math.Max(0, panel1.Width + dx);
            displayFrame1.Top += dy;
            displayFrame1.Left += dx;
            displayFrame1.Width = Math.Max(0, displayFrame1.Width - dx);
            displayArrow1.Top += dy;

            // Vertical line (top and bottom part) and its arrows
            panel3.Left += dx;
            panel3.Height = Math.Max(0, panel3.Height + dy);
            panel2.Left += dx;
            panel2.Top += dy;
            panel2.Height = Math.Max(0, panel2.Height - dy);
            displayArrow2.Left += dx;
            displayArrow4.Left += dx;

            // Place name and coordinates
            displayLabel3.Top += dy;
            displayLabel4.Top += dy;
            displayLabel5.Top += dy;
        }

        // The wide layout works from the designer positions; give it the moved ones.
        foreach (var c in parts)
            WideLayout.Forget(c);

        displayLabel3.Text = GluonApp.HomeName;
        displayLabel4.Text = FormatCoordinate(GluonApp.HomeLat.ToString(CultureInfo.InvariantCulture), "N", "S") ?? designlat;
        displayLabel5.Text = FormatCoordinate(GluonApp.HomeLon.ToString(CultureInfo.InvariantCulture), "E", "W") ?? designlon;
    }

    private string designname, designlat, designlon;

    /// <summary>51.8113 becomes 51°48'40.68" N, like the original labels. Text that isn't a number is shown as it is.</summary>
    public static string FormatCoordinate(string value, string positive, string negative)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (!double.TryParse(value.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            return value;
        var a = Math.Abs(v);
        int deg = (int)a;
        int min = (int)((a - deg) * 60);
        double sec = ((a - deg) * 60 - min) * 60;
        return string.Format(CultureInfo.InvariantCulture, "{0}°{1:00}'{2:00.00}\" {3}", deg, min, sec, v < 0 ? negative : positive);
    }

    /// <summary>Picks up changed settings: moves the crosshair and loads the radar again.</summary>
    public void ApplySettings()
    {
        PlaceCrosshair();
        GluonApp.MainWindow?.Relayout(this);
        RefreshList();
    }

    /// <summary>The newest radar picture (500×512), for picking the home location in the settings.</summary>
    public BitmapSource LatestImage => images != null && images.Length > 0 ? images[^1] : null;

    // This performs a new request
    public void RefreshList()
    {
        updatetimer.Stop();
        movearrowstimer.Stop();

        int radarleft = radar.Left, radartop = radar.Top, radarw = radar.W, radarh = radar.H;
        int arroww = movearrow1.W, arrowh = movearrow1.H;
        updatethread = Task.Run(() => UpdateThread(radarleft, radartop, radarw, radarh, arroww, arrowh));
    }

    // This handles failures
    private void HandleFail(string message)
    {
        GluonApp.WriteLogLine(message);
        updatefailed = true;

        // First error after success?
        if(nextupdatedelay == NORMAL_UPDATE_DELAY)
        {
            // Try again earlier
            nextupdatedelay = QUICK_UPDATE_DELAY;
        }
        else
        {
            // Increase the delay
            nextupdatedelay = nextupdatedelay * 2;

            // Limit delay to 10 min
            if(nextupdatedelay > MAX_UPDATE_DELAY)
            {
                nextupdatedelay = MAX_UPDATE_DELAY;
                // TODO: Something is obviously wrong. Sound the alarm!
            }
        }
    }

    // This is called when an update completes
    private void UpdateComplete()
    {
        if(!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new VoidEventHandler(UpdateComplete));
        }
        else
        {
            if(updatefailed)
            {
                failbutton.Text = "Scan Failed";
                failbutton.StartWarningFlash();
                incomingbutton.Text = "N / A";
                incomingbutton.StopWarningFlash();
                clearbutton.Text = "N / A";
                clearbutton.StopInfoFlash();
            }
            else
            {
                failbutton.Text = "Scan OK";
                failbutton.StopWarningFlash();
                incomingbutton.Text = incomingtext;
                if(flashincoming)
                    incomingbutton.StartWarningFlash();
                else
                    incomingbutton.StopWarningFlash();
                clearbutton.Text = cleartext;
                if(flashclear)
                    clearbutton.StartInfoFlash();
                else
                    clearbutton.StopInfoFlash();
            }

            // Start timer for next update
            updatetimer.Interval = nextupdatedelay;
            updatetimer.Start();
        }
    }

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("LcarsHome/1.0");
        c.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
        return c;
    }

    // Background downloading and processing
    private void UpdateThread(int radarleft, int radartop, int radarw, int radarh, int arroww, int arrowh)
    {
        bool failed = false;
        string failmsg = "";
        byte[] data = null;
        byte[] raindata = null;
        DateTime starttime = new DateTime();

        try
        {
            // Download!
            data = http.GetByteArrayAsync(GluonApp.Setting("buienradar.url", ADDRESS)).GetAwaiter().GetResult();
        }
        catch(Exception e)
        {
            failed = true;
            failmsg = "Failed to update buienradar. Web request " + e.GetType().Name + ": " + e.Message;
        }

        if(!failed)
        {
            // The same loop without the map tells exactly where it rains. If it can't be had,
            // frames are compared with the first frame like the original did.
            try
            {
                var rainurl = GluonApp.Setting("buienradar.rainurl", ADDRESS == GluonApp.Setting("buienradar.url", ADDRESS) ? RAIN_ADDRESS : "");
                if(!string.IsNullOrEmpty(rainurl))
                    raindata = http.GetByteArrayAsync(rainurl).GetAwaiter().GetResult();
            }
            catch(Exception e)
            {
                GluonApp.WriteLogLine("Buienradar rain layer not available: " + e.Message);
                raindata = null;
            }
        }

        if(!failed)
        {
            BitmapSource[] newimages = null;
            try
            {
                // Time at which the animation starts
                DateTime now = DateTime.Now.AddMinutes(ADJUST_TIME_MINUTES);
                int nearest5min = (int)(Math.Round((double)now.Minute / (double)5) * (double)5);
                starttime = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0);
                starttime = starttime.AddMinutes(nearest5min);

                // Disassemble the image into separate images and process them
                var (frames, width, height) = GifFrames.Decode(data);
                List<uint[]> masks = null;
                if(raindata != null)
                {
                    try
                    {
                        var (mframes, mw, mh) = GifFrames.Decode(raindata);
                        if((mw == width) && (mh == height) && (mframes.Count == frames.Count))
                            masks = mframes;
                    }
                    catch(Exception)
                    {
                        masks = null;
                    }
                }

                var processed = RadarProcessor.Process(frames, width, height, masks, LOCATION_X, LOCATION_Y, LOCATION_RADIUS);
                newimages = processed.Frames.Select(f => GifFrames.ToBitmap(f, width, height)).ToArray();

                // Show incoming time
                if(processed.IncomingFrame is int inc)
                {
                    DateTime incomingtime = starttime.AddMinutes(inc * FRAME_MINUTES);
                    incomingtext = incomingtime.Hour + ":" + incomingtime.Minute.ToString("00");
                    flashincoming = true;
                }
                else
                {
                    incomingtext = "N / A";
                    flashincoming = false;
                }

                // Show clear time
                if(processed.ClearFrame is int clr)
                {
                    DateTime cleartime = starttime.AddMinutes(clr * FRAME_MINUTES);
                    cleartext = cleartime.Hour + ":" + cleartime.Minute.ToString("00");
                    flashclear = true;
                }
                else
                {
                    cleartext = "N / A";
                    flashclear = false;
                }
            }
            catch(Exception e)
            {
                failed = true;
                failmsg = "Failed to update buienradar. Image processing " + e.GetType().Name + ": " + e.Message;
                newimages = null;
            }

            // Buienradar's forecast for home tells better than the radar picture when rain comes
            // and goes (the picture is only checked when the forecast can't be had).
            try
            {
                var forecast = RainForecast.FetchAsync(http, GluonApp.HomeLat, GluonApp.HomeLon, DateTime.Now).GetAwaiter().GetResult();
                if(forecast.Incoming is DateTime fi)
                {
                    incomingtext = fi <= DateTime.Now ? "Now" : fi.Hour + ":" + fi.Minute.ToString("00");
                    flashincoming = true;
                }
                else
                {
                    incomingtext = "N / A";
                    flashincoming = false;
                }
                if(forecast.Clear is DateTime fc)
                {
                    cleartext = fc.Hour + ":" + fc.Minute.ToString("00");
                    flashclear = true;
                }
                else
                {
                    cleartext = "N / A";
                    flashclear = false;
                }
            }
            catch(Exception e)
            {
                GluonApp.WriteLogLine("Buienradar rain forecast not available, using the radar picture: " + e.Message);
            }

            if(newimages != null && newimages.Length > 0)
            {
                // Set up some random arrow locations, for decorative reason
                Random rnd = new Random();
                var locations = new Point[newimages.Length];
                Point offset = new Point(radarleft + 100 + rnd.Next(Math.Max(1, radarw - arroww - 100)), radartop + 100 + rnd.Next(Math.Max(1, radarh - arrowh - 100)));
                for(int i = 0; i < newimages.Length; i++)
                    locations[i] = new Point(offset.X + rnd.Next(100) - 50, offset.Y + rnd.Next(100) - 50);

                Dispatcher.Invoke(() =>
                {
                    images = newimages;
                    arrowlocations = locations;
                    imageindex = 0;
                    firstimagetime = starttime;
                });
                nextupdatedelay = NORMAL_UPDATE_DELAY;
            }
            else if(!failed)
            {
                failed = true;
                failmsg = "Failed to update buienradar. The animation has no frames.";
            }
        }

        // Handle failure
        if(failed)
            HandleFail(failmsg);
        else
            updatefailed = false;

        // We're done updating (either successful or failed)
        UpdateComplete();
    }

    // This shows a specific frame by index
    private void ShowIndex(int index)
    {
        imageindex = index;

        // Labels
        DateTime frametime = firstimagetime.AddMinutes(imageindex * FRAME_MINUTES);
        timelabel.Text = frametime.Hour + ":" + frametime.Minute.ToString("00");
        framelabel.Text = imageindex.ToString("00");

        // Image
        if(images != null && imageindex < images.Length)
            radar.Image = images[imageindex];
    }

    // When panel is shown
    public override void OnShow()
    {
        base.OnShow();

        // The original waited here for a running update; this one shows the frames it has and
        // swaps in the new ones when the update completes.

        // Setup animation
        ShowIndex(0);
        animatetimer.Start();
        holdbutton.StopInfoFlash();
        movearrowstimer.Start();
    }

    // When panel is hidden
    public override void OnHide()
    {
        base.OnHide();
        animatetimer.Stop();
        movearrowstimer.Stop();
        holdbutton.StopInfoFlash();
    }

    // Update!
    private void updatetimer_Tick(object sender, EventArgs e)
    {
        updatetimer.Stop();

        // We don't want to update while watching
        if(!this.Visible)
        {
            RefreshList();
        }
        else
        {
            updatetimer.Interval = IMMEDIATE_UPDATE_DELAY;
            updatetimer.Start();
        }
    }

    // Toggle animation
    private void holdbutton_Click(object sender, EventArgs e)
    {
        if(!holdbutton.IsInfoFlashing)
        {
            animatetimer.Stop();
            holdbutton.StartInfoFlash();
        }
        else
        {
            animatetimer.Start();
            holdbutton.StopInfoFlash();
        }
    }

    // Animate
    private void animatetimer_Tick(object sender, EventArgs e)
    {
        if(images == null)
            return;

        imageindex++;
        if(imageindex == images.Length)
            imageindex = 0;

        ShowIndex(imageindex);
    }

    // Back to overview
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }

    // One frame back
    private void backbutton_Click(object sender, EventArgs e)
    {
        if(images == null)
            return;

        imageindex--;
        if(imageindex < 0)
            imageindex = 0;

        ShowIndex(imageindex);
    }

    // One frame forward
    private void forwardbutton_Click(object sender, EventArgs e)
    {
        if(images == null)
            return;

        imageindex++;
        if(imageindex == images.Length)
            imageindex = images.Length - 1;

        ShowIndex(imageindex);
    }

    // Move arrows (purely decorative)
    private void movearrowstimer_Tick(object sender, EventArgs e)
    {
        if(arrowlocations != null)
        {
            Point dest = arrowlocations[Math.Min(imageindex, arrowlocations.Length - 1)];
            movearrow1.Left = ((int)dest.X + movearrow1.Left) / 2;
            movearrow2.Top = ((int)dest.Y + movearrow2.Top) / 2;
        }
    }
}
