#nullable disable
using System.IO;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using LcarsHome.Gluon;
using MouseEventArgs = LcarsHome.Gluon.GMouseEventArgs;

namespace LcarsHome.Panels;

// Ported from Multimedia/InternetDisplayPanel.cs. The Internet Explorer control is replaced by
// WebView2 (Edge). The composition variant is used so the LCARS corners and animations draw over it.
public partial class InternetDisplayPanel
{
    private int scrolldelta;
    private int scrolloffset;
    private bool scrollpressed;
    private WebView2CompositionControl browser;
    private static CoreWebView2Environment environment;
    private DisplayButton[] linkbuttons;

    // Constructor
    public InternetDisplayPanel()
    {
        InitializeGluon();

        // The original coloured the address box like a button
        addressbox.ColorBackground = ColorIndex.ControlNormal;
        addressbox.ColorText = ColorIndex.ControlNormalText;

        // Link buttons, in reading order
        linkbuttons = new[] { displayButton3, displayButton5, displayButton1, displayButton2, displayButton9, displayButton8,
                              displayButton7, displayButton6, displayButton10, displayButton11 };
        SetupLinks();

        browserframe.SizeChanged += (_, _) => SizeBrowser();
    }

    /// <summary>
    /// The original's links, with the sites that no longer exist replaced. Settings.cfg can set
    /// them: internet.links = "Google=www.google.com; NS=www.ns.nl; ...".
    /// </summary>
    /// <summary>Picks up changed link settings.</summary>
    public void ApplySettings() => SetupLinks();

    private void SetupLinks()
    {
        var links = new List<(string name, string url)>
        {
            ("Google", "www.google.com"), ("Outlook", "outlook.live.com"), ("YouTube", "www.youtube.com"), ("NS", "www.ns.nl"),
            ("Weer", "www.weer.nl"), ("AH", "www.ah.nl"), ("Nu.nl", "www.nu.nl"), ("Arriva", "www.arriva.nl"),
            ("Wikipedia", "nl.wikipedia.org"),
        };
        var ha = GluonApp.Setting("homeassistant.url", "");
        if (ha.Length > 0)
            links.Add(("Home Assistant", ha));

        var custom = GluonApp.Setting("internet.links", "");
        if (custom.Length > 0)
        {
            links.Clear();
            foreach (var part in custom.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int eq = part.IndexOf('=');
                if (eq > 0)
                    links.Add((part.Substring(0, eq).Trim(), part.Substring(eq + 1).Trim()));
            }
        }

        for (int i = 0; i < linkbuttons.Length; i++)
        {
            if (i < links.Count)
            {
                linkbuttons[i].Text = links[i].name;
                linkbuttons[i].Tag = links[i].url;
                linkbuttons[i].Visible = true;
            }
            else
            {
                linkbuttons[i].Visible = false;
            }
        }
    }

    private void SizeBrowser()
    {
        if (browser == null)
            return;
        browser.Width = Math.Max(20, browserframe.W);
        browser.Height = Math.Max(20, browserframe.H);
    }

    // Show links panel
    public void ShowLinks()
    {
        browserframe.H = inputframe.Bottom - linksframe.H - browserframe.Top - (inputbutton.Top - inputframe.Bottom);
        linksbutton.StartInfoFlash();
        inputbutton.StopInfoFlash();
        optionsbutton.StopInfoFlash();
        inputframe.Hide();
        optionsframe.Hide();
        linksframe.Left = inputframe.Left;
        linksframe.Top = inputframe.Bottom - linksframe.H;
        linksframe.Show();
    }

    // Show options panel
    public void ShowOptions()
    {
        browserframe.H = inputframe.Bottom - optionsframe.H - browserframe.Top - (inputbutton.Top - inputframe.Bottom);
        linksbutton.StopInfoFlash();
        inputbutton.StopInfoFlash();
        optionsbutton.StartInfoFlash();
        inputframe.Hide();
        linksframe.Hide();
        optionsframe.Left = inputframe.Left;
        optionsframe.Top = inputframe.Bottom - optionsframe.H;
        optionsframe.Show();
    }

    // Show input panel
    public void ShowInput()
    {
        browserframe.H = inputframe.Top - browserframe.Top - (inputbutton.Top - inputframe.Bottom);
        inputbutton.StartInfoFlash();
        linksbutton.StopInfoFlash();
        optionsbutton.StopInfoFlash();
        optionsframe.Hide();
        linksframe.Hide();
        inputframe.Show();
    }

    // Show browser only
    public void MaximizeBrowser()
    {
        browserframe.H = inputbutton.Top - browserframe.Top - (inputbutton.Top - inputframe.Bottom);
        inputbutton.StopInfoFlash();
        linksbutton.StopInfoFlash();
        optionsbutton.StopInfoFlash();
        optionsframe.Hide();
        inputframe.Hide();
        linksframe.Hide();
    }

    // This resets the page
    public void Reset()
    {
        ShowLinks();
        if (browser?.CoreWebView2 != null)
        {
            browser.CoreWebView2.Stop();
            browser.CoreWebView2.NavigateToString(BlankPage());
        }
        sizelabel.Text = "";
    }

    private static string BlankPage()
    {
        var c = GluonApp.Colors[ColorIndex.ControlColor3];
        return $"<html><body style=\"background:#{c.R:X2}{c.G:X2}{c.B:X2}\"></body></html>";
    }

    private static System.Drawing.Color PageColor()
    {
        var c = GluonApp.Colors[ColorIndex.ControlColor3];
        return System.Drawing.Color.FromArgb(c.R, c.G, c.B);
    }

    private bool IsYouTubeVideo => browser?.Source != null && browser.Source.ToString().ToLowerInvariant().Contains("youtube.com/watch");

    // This updates the option buttons
    private void UpdateOptionButtons()
    {
        showvideobutton.Enabled = IsYouTubeVideo;
        showvideobutton.SetupColors(GluonApp.Colors);
        showvideobutton.StopWarningFlash();
    }

    /// <summary>Opens a map of the home location (the overview's Map button; new).</summary>
    public void ShowMap()
    {
        var lat = GluonApp.Setting("map.lat", GluonApp.HomeLat.ToString(CultureInfo.InvariantCulture));
        var lon = GluonApp.Setting("map.lon", GluonApp.HomeLon.ToString(CultureInfo.InvariantCulture));
        var zoom = GluonApp.Setting("map.zoom", "15");
        var template = GluonApp.Setting("map.url", "https://www.openstreetmap.org/#map={zoom}/{lat}/{lon}");
        pendingaddress = template.Replace("{zoom}", zoom).Replace("{lat}", lat).Replace("{lon}", lon);
        addressbox.Text = pendingaddress;
    }

    private string pendingaddress;

    /// <summary>Opens an address when the screen shows (the traffic screen's route maps).</summary>
    public void ShowAddress(string address)
    {
        pendingaddress = address;
        addressbox.Text = pendingaddress;
    }

    // When panel is shown
    public override async void OnShow()
    {
        addressbox.SetupColors(GluonApp.Colors);
        UpdateOptionButtons();
        ShowLinks();
        base.OnShow();
        GluonApp.Power.DisablePowerSave();

        // Create the browser (not in the CI smoke test: build servers can't show it)
        if (browser == null && !GluonApp.SmokeTest)
        {
            try
            {
                environment ??= await CoreWebView2Environment.CreateAsync(null,
                    Path.Combine(GluonApp.SettingsPath, "WebView2"));
                var b = new WebView2CompositionControl { DefaultBackgroundColor = PageColor() };
                browserframe.Children.Insert(0, b);
                System.Windows.Controls.Canvas.SetLeft(b, 0);
                System.Windows.Controls.Canvas.SetTop(b, 0);
                browser = b;
                SizeBrowser();
                await b.EnsureCoreWebView2Async(environment);
                var core = b.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.NewWindowRequested += browser_NewWindow;
                core.NavigationStarting += browser_Navigating;
                core.SourceChanged += (_, _) => ShowAddress();
                core.NavigationCompleted += browser_DocumentCompleted;
                core.DownloadStarting += browser_FileDownload;
                core.ContentLoading += (_, _) => UpdateOptionButtons();
                core.NavigateToString(BlankPage());
            }
            catch (Exception ex)
            {
                // No WebView2 runtime: the page stays empty
                GluonApp.WriteLogLine("Internet: the browser could not start: " + ex.Message);
                sizelabel.Text = "Offline";
                if (browser != null)
                {
                    browserframe.Children.Remove(browser);
                    browser = null;
                }
            }
        }

        if (pendingaddress != null && browser?.CoreWebView2 != null)
        {
            addressbox.Text = pendingaddress;
            pendingaddress = null;
            MaximizeBrowser();
            gobutton_Click(this, EventArgs.Empty);
        }
    }

    // When panel is hidden
    public override void OnHide()
    {
        onscreenbutton.StopInfoFlash();
        scrolltimer.Stop();
        GluonApp.Sounds.Stop("list");

        base.OnHide();
        Reset();
        GluonApp.Power.EnablePowerSave();
    }

    // Back to overview
    private void overviewbutton_Click(object sender, EventArgs e)
    {
        GluonApp.MainWindow.ShowTaggedPanel("overview");
    }

    // Navigate to given address
    private void gobutton_Click(object sender, EventArgs e)
    {
        if (browser?.CoreWebView2 == null)
        {
            GluonApp.Sounds.Play("error");
            return;
        }
        var address = addressbox.Text.Trim();
        if (address.Length == 0)
            return;
        if (!address.Contains("://"))
        {
            // Something without dots or with spaces is a search, like in Edge
            if (address.Contains(' ') || !address.Contains('.'))
                address = "https://www.google.com/search?q=" + Uri.EscapeDataString(address);
            else
                address = "https://" + address;
        }
        try
        {
            browser.CoreWebView2.Navigate(address);
        }
        catch (ArgumentException)
        {
            GluonApp.Sounds.Play("error");
        }
    }

    // Back to previous page
    private void backbutton_Click(object sender, EventArgs e)
    {
        if (browser?.CoreWebView2?.CanGoBack == true)
            browser.CoreWebView2.GoBack();
    }

    // Show/hide Input
    private void inputbutton_Click(object sender, EventArgs e)
    {
        if (!inputframe.Visible)
            ShowInput();
        else
            MaximizeBrowser();
    }

    // Show/hide links
    private void linksbutton_Click(object sender, EventArgs e)
    {
        if (!linksframe.Visible)
            ShowLinks();
        else
            MaximizeBrowser();
    }

    // Show the address of the page
    private void ShowAddress()
    {
        var url = browser?.Source;
        if (url == null || !url.IsAbsoluteUri)
            return;

        // Ignore everything that startswith about: or data:
        var scheme = url.Scheme.ToLowerInvariant();
        if (scheme != "about" && scheme != "data")
        {
            // When the website address begins with http(s): then hide that part
            var s = url.ToString();
            if (scheme == "http" || scheme == "https")
                s = s.Substring(scheme.Length + 3);
            addressbox.Text = s;
        }
    }

    // Browser navigates to different page
    private void browser_Navigating(object sender, CoreWebView2NavigationStartingEventArgs e)
    {
        sizelabel.Text = "Loading";
    }

    // Browser is done loading page
    private async void browser_DocumentCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        UpdateOptionButtons();
        ShowAddress();

        // The original showed the size of the page here
        try
        {
            var size = await browser.CoreWebView2.ExecuteScriptAsync("document.documentElement.outerHTML.length");
            sizelabel.Text = e.IsSuccess ? size : "Failed";
        }
        catch (Exception)
        {
            sizelabel.Text = "";
        }
    }

    // Browser downloads a file: they go to the Downloads folder (see the downloads screen)
    private void browser_FileDownload(object sender, CoreWebView2DownloadStartingEventArgs e)
    {
        e.Handled = true;
        try
        {
            e.ResultFilePath = Path.Combine(GluonApp.DownloadsPath, Path.GetFileName(e.ResultFilePath));
        }
        catch (Exception)
        {
        }
        sizelabel.Text = "Downloading";
        e.DownloadOperation.StateChanged += (_, _) =>
        {
            var state = e.DownloadOperation.State;
            sizelabel.Text = state == CoreWebView2DownloadState.Completed ? "Downloaded" : state.ToString();
            GluonApp.Sounds.Play(state == CoreWebView2DownloadState.Completed ? "208" : "error");
        };
    }

    // Browser wants to open a new window
    private void browser_NewWindow(object sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        // We won't let it, but open the page here instead.
        e.Handled = true;
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out _))
            browser.CoreWebView2.Navigate(e.Uri);
    }

    // Link button event handler
    private void TaggedLinkClick(object sender, EventArgs e)
    {
        string tag = (string)((sender as DisplayButton).Tag);
        addressbox.Text = tag;
        MaximizeBrowser();
        gobutton_Click(sender, e);
    }

    private void ScrollBy(int delta)
    {
        if (browser?.CoreWebView2 != null)
            _ = browser.CoreWebView2.ExecuteScriptAsync($"window.scrollBy(0, {delta});");
    }

    // Press on scrollbar
    private void scrollbar_MouseDown(object sender, MouseEventArgs e)
    {
        GluonApp.Sounds.PlayLoop("list");
        scrolloffset = e.Y;
        scrollpressed = true;
    }

    // Mouse over scrollbar
    private void scrollbar_MouseMove(object sender, MouseEventArgs e)
    {
        // Dragging?
        if (scrollpressed)
        {
            ScrollBy((e.Y - scrolloffset) * 3);
            scrolloffset = e.Y;
        }
    }

    // Release scrollbar
    private void scrollbar_MouseUp(object sender, MouseEventArgs e)
    {
        if (scrollpressed)
        {
            GluonApp.Sounds.Stop("list");
            GluonApp.Sounds.Play("214");
            scrollpressed = false;
        }
    }

    // Handle keypresses in address box
    private void addressbox_KeyDown(object sender, KeyEventArgs e)
    {
        // Go when enter is pressed
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            gobutton_Click(sender, EventArgs.Empty);
            e.Handled = true;
        }
    }

    // Start scrolling up
    private void scrollupbutton_MouseDown(object sender, MouseEventArgs e)
    {
        scrolldelta = -50;
        scrolltimer.Start();
        scrolltimer_Tick(sender, EventArgs.Empty);
        GluonApp.Sounds.PlayLoop("list");
    }

    // Start scrolling down
    private void scrolldownbutton_MouseDown(object sender, MouseEventArgs e)
    {
        scrolldelta = 50;
        scrolltimer.Start();
        scrolltimer_Tick(sender, EventArgs.Empty);
        GluonApp.Sounds.PlayLoop("list");
    }

    // Stop scrolling
    private void scrollbutton_MouseUp(object sender, MouseEventArgs e)
    {
        scrolltimer.Stop();
        GluonApp.Sounds.Stop("list");
        GluonApp.Sounds.Play("214");
    }

    // Scroll!
    private void scrolltimer_Tick(object sender, EventArgs e)
    {
        ScrollBy(scrolldelta);
    }

    // Show/hide options
    private void optionsbutton_Click(object sender, EventArgs e)
    {
        if (!optionsframe.Visible)
            ShowOptions();
        else
            MaximizeBrowser();
    }

    // Show the page on the other screen
    private void onscreenbutton_Click(object sender, EventArgs e)
    {
        if (browser?.Source == null || !browser.Source.IsAbsoluteUri || browser.Source.Scheme == "data")
        {
            GluonApp.Sounds.Play("error");
            return;
        }
        GluonApp.Display.ShowWeb(browser.Source.ToString(), environment);
        onscreenbutton.StartInfoFlash();
    }

    // Show video
    private void showvideobutton_Click(object sender, EventArgs e)
    {
        if (browser?.Source == null)
            return;

        Uri url = browser.Source;

        // Check if we're at a youtube video page
        if (IsYouTubeVideo)
        {
            // Find the youtube video ID from the url query (it is right after v=)
            int vpos = url.Query.IndexOf("v=");
            if (vpos > -1)
            {
                string id;
                int endpos = url.Query.IndexOf("&", vpos + 1);
                if (endpos == -1)
                    id = url.Query.Substring(vpos + 2);
                else
                    id = url.Query.Substring(vpos + 2, endpos - (vpos + 2));

                // Play this youtube video fullscreen (and stop it here)
                onscreenbutton.StopInfoFlash();
                _ = browser.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('video').forEach(v => v.pause());");
                GluonApp.Display.ShowWeb("https://www.youtube.com/embed/" + Uri.EscapeDataString(id) + "?autoplay=1&rel=0", environment);
                showvideobutton.StopWarningFlash();
            }
            else
            {
                // Unable to find the movie id
                showvideobutton.StartWarningFlash();
            }
        }
    }
}
