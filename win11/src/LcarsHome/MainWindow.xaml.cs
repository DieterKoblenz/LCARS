using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LcarsHome.Core.Agenda;
using LcarsHome.Gluon;
using LcarsHome.Panels;

namespace LcarsHome;

/// <summary>
/// Ported from the original MainForm: holds every panel at 0,0 (1280×1024), switches between
/// them by tag, runs the screensaver (back to the overview in the dark scheme after 100 seconds)
/// and checks agenda alarms.
/// </summary>
public partial class MainWindow : Window
{
    private const int ORIG_RES_WIDTH = 1280;
    private const int ORIG_RES_HEIGHT = 1024;

    private readonly List<DisplayPanel> panels = new();
    private readonly GTimer screensaver = new(100000);
    private readonly GTimer activitychecker = new(1000);
    private readonly GTimer alarmchecker = new(10000);

    private bool savingmode;
    private int disablecounter;
    private Point lastmousepos;
    private DateTime lastalarmcheck = DateTime.Now;
    private bool alarmactive;
    private bool fullscreen;

    public string NextPanelTag { get; private set; } = "";
    public string CurrentPanelTag { get; private set; } = "";

    public OverviewDisplayPanel OverviewPanel { get; }
    public AccessDisplayPanel AccessPanel { get; }
    public ErrorDisplayPanel ErrorPanel { get; }
    public AgendaDisplayPanel AgendaPanel { get; }
    public AgendaEditDisplayPanel AgendaDayPanel { get; }
    public AgendaItemDisplayPanel AgendaItemPanel { get; }
    public NotesDisplayPanel NotesPanel { get; }
    public GroceriesDisplayPanel GroceriesPanel { get; }
    public AddGroceriesDisplayPanel AddGroceriesPanel { get; }
    public BuienradarDisplayPanel BuienradarPanel { get; }
    public TreintijdenDisplayPanel TreintijdenPanel { get; }
    public TrafficDisplayPanel TrafficPanel { get; }
    public MediaPlayerDisplayPanel MediaPlayerPanel { get; }
    public LibraryBrowserDisplayPanel LibraryBrowser { get; }
    public LibrarySearchDisplayPanel LibrarySearch { get; }
    public PlaylistsDisplayPanel PlaylistsPanel { get; }
    public InternetDisplayPanel InternetPanel { get; }
    public ObexTransferDisplayPanel ObexTransferPanel { get; }
    public SettingsDisplayPanel SettingsPanel { get; }

    public MainWindow()
    {
        InitializeComponent();
        GluonApp.MainWindow = this;

        // Same tags as the original MainForm
        OverviewPanel = Add(new OverviewDisplayPanel(), "overview");
        AgendaPanel = Add(new AgendaDisplayPanel(), "agenda");
        AgendaDayPanel = Add(new AgendaEditDisplayPanel(), "agendaday");
        AgendaItemPanel = Add(new AgendaItemDisplayPanel(), "agendaitem");
        BuienradarPanel = Add(new BuienradarDisplayPanel(), "buienradar");
        TreintijdenPanel = Add(new TreintijdenDisplayPanel(), "treintijden");
        TrafficPanel = Add(new TrafficDisplayPanel(), "traffic");
        AccessPanel = Add(new AccessDisplayPanel(), "accessport");
        GroceriesPanel = Add(new GroceriesDisplayPanel(), "groceries");
        AddGroceriesPanel = Add(new AddGroceriesDisplayPanel(), "addgroceries");
        ErrorPanel = Add(new ErrorDisplayPanel(), "error");
        NotesPanel = Add(new NotesDisplayPanel(), "notes");
        MediaPlayerPanel = Add(new MediaPlayerDisplayPanel(), "mediaplayer");
        LibraryBrowser = Add(new LibraryBrowserDisplayPanel(), "librarybrowser");
        LibrarySearch = Add(new LibrarySearchDisplayPanel(), "searchlibrary");
        PlaylistsPanel = Add(new PlaylistsDisplayPanel(), "playlists");
        InternetPanel = Add(new InternetDisplayPanel(), "internet");
        ObexTransferPanel = Add(new ObexTransferDisplayPanel(), "transferobex");
        SettingsPanel = Add(new SettingsDisplayPanel(), "settings");

        // Exchange some references
        AgendaPanel.DayEditor = AgendaDayPanel;
        AgendaPanel.ItemEditor = AgendaItemPanel;
        AgendaDayPanel.ItemEditor = AgendaItemPanel;

        SetupColors(GluonApp.Colors);

        screensaver.Tick += screensaver_Tick;
        screensaver.Start();
        activitychecker.Tick += activitychecker_Tick;
        activitychecker.Start();
        alarmchecker.Tick += alarmchecker_Tick;
        alarmchecker.Start();

        GluonApp.SettingsChanged += SettingsChanged;
        PreviewKeyDown += MainWindow_KeyDown;
        PreviewMouseDown += (_, _) => UserActivity();
        PreviewTouchDown += (_, _) => UserActivity();

        // Start stuff up
        TreintijdenPanel.RefreshList();
        BuienradarPanel.RefreshList();
        if (!GluonApp.SmokeTest)
            TrafficPanel.RefreshList();
        clientarea.SizeChanged += (_, _) => FitToWindow();
        DpiChanged += (_, _) => FitToWindow();
        Loaded += (_, _) =>
        {
            ShowTaggedPanel("overview");
            GluonApp.HomeAssistant?.Start();
        };
    }

    /// <summary>Home Assistant changed notes, groceries or appointments: refresh what is on screen.</summary>
    public void HomeAssistantChanged()
    {
        OverviewPanel.UpdateAgenda();
        OverviewPanel.UpdateNotes();
        foreach (var p in panels)
        {
            if (p.Visible && p is IHomeAssistantRefresh r)
                r.RefreshFromHomeAssistant();
        }
    }

    /// <summary>The settings screen saved new settings: the screens that use them pick them up.</summary>
    private void SettingsChanged()
    {
        SetupColors(GluonApp.Colors);
        BuienradarPanel.ApplySettings();
        InternetPanel.ApplySettings();
        TreintijdenPanel.RefreshList();
        TrafficPanel.ApplySettings();
    }

    private T Add<T>(T panel, string tag) where T : DisplayPanel
    {
        panel.Tag = tag;
        panel.Width = ORIG_RES_WIDTH;
        panel.Height = ORIG_RES_HEIGHT;
        System.Windows.Controls.Canvas.SetLeft(panel, 0);
        System.Windows.Controls.Canvas.SetTop(panel, 0);
        panel.Visible = false;
        panels.Add(panel);
        panelhost.Children.Add(panel);
        return panel;
    }

    /// <summary>Width of the screen in original pixels; the height is always 1024.</summary>
    public int ScreenWidth { get; private set; } = ORIG_RES_WIDTH;

    /// <summary>
    /// A wider screen gets wider screens instead of black bars (see WideLayout). The height stays
    /// 1024 (scaled to fit), the width follows the window shape and is never narrower than the
    /// original 1280.
    /// </summary>
    private void FitToWindow()
    {
        if (forcedwidth > 0)
            return;
        // The client area, not the Viewbox: a Viewbox is only as big as its scaled content, so its
        // shape is always 5:4 and the screens never got wider.
        double w = clientarea.ActualWidth, h = clientarea.ActualHeight;
        if (w <= 0 || h <= 0)
            return;
        int width = (int)Math.Round(ORIG_RES_HEIGHT * w / h);
        if (Math.Max(ORIG_RES_WIDTH, width) != ScreenWidth)
            GluonApp.WriteLogLine($"Screen {w:0}×{h:0} (DPI scale {VisualTreeHelper.GetDpi(this).DpiScaleX:0.##}): screens laid out {Math.Max(ORIG_RES_WIDTH, width)} wide.");
        SetScreenWidth(width);
    }

    private int forcedwidth;

    /// <summary>Back to following the window's shape (after the smoke test forced a width).</summary>
    public void FollowWindow()
    {
        forcedwidth = 0;
        clientarea.UpdateLayout();
        FitToWindow();
    }

    /// <summary>Lays the screens out for a given width (the smoke test uses this for widescreen screenshots).</summary>
    public void SetScreenWidth(int width, bool force = false)
    {
        if (force)
            forcedwidth = width;
        width = Math.Max(ORIG_RES_WIDTH, width);
        if (width == ScreenWidth)
            return;
        ScreenWidth = width;
        panelhost.Width = width;
        foreach (var p in panels)
        {
            p.Width = width;
            WideLayout.Apply(p, p.PanelTag, width - ORIG_RES_WIDTH);
        }
    }

    /// <summary>Lays one screen out again for the current width (after it moved controls itself).</summary>
    public void Relayout(DisplayPanel p) => WideLayout.Apply(p, p.PanelTag, ScreenWidth - ORIG_RES_WIDTH);

    /// <summary>All panel tags, for the smoke test.</summary>
    public IEnumerable<string> PanelTags => panels.Select(p => p.PanelTag);

    // This shows the panel with the given tag
    /// <summary>True when files can be sent over Bluetooth (the transfer screen).</summary>
    public bool CanTransfer => GluonApp.Bluetooth.Available;

    /// <summary>Sends a file over Bluetooth and returns to the given screen afterwards.</summary>
    public bool TransferFile(string filepathname, string returnpanel)
    {
        // The original sent files up to 100 MB
        var fi = new System.IO.FileInfo(filepathname);
        if (!fi.Exists || fi.Length >= 100000000)
            return false;
        ObexTransferPanel.TransferSingleObject(new TransferObject
        {
            Filename = fi.Name,
            MimeType = BluetoothManager.MimeType(fi.Name),
            Data = System.IO.File.ReadAllBytes(filepathname),
        });
        ObexTransferPanel.ReturnPanel = returnpanel;
        ShowTaggedPanel("transferobex");
        return true;
    }

    public void ShowTaggedPanel(string tag)
    {
        NextPanelTag = tag;

        // First hide any panels
        foreach (var p in panels)
        {
            if (p.Visible && !string.Equals(p.PanelTag, tag, StringComparison.OrdinalIgnoreCase))
            {
                p.Hide();
                p.OnHide();
            }
        }

        // Now show the panel we need
        foreach (var p in panels)
        {
            if (!p.Visible && string.Equals(p.PanelTag, tag, StringComparison.OrdinalIgnoreCase))
            {
                p.OnShow();
                p.Show();
                CurrentPanelTag = p.PanelTag;
            }
        }
    }

    public void SetupColors(ColorPalette c)
    {
        Background = c.Brush(ColorIndex.WindowBackground);
        panelhost.Background = c.Brush(ColorIndex.WindowBackground);
        foreach (var p in panels)
            p.SetupColors(c);
    }

    // This reports user input, so that the screensaver is not kicking in too soon
    public void UserActivity()
    {
        if (disablecounter == 0)
        {
            screensaver.Stop();
            screensaver.Start();
        }

        if (savingmode)
        {
            savingmode = false;
            GluonApp.Colors.SetupNormalScheme();
            SetupColors(GluonApp.Colors);
        }

        if (alarmactive)
            StopAlarm();

        lastmousepos = MouseScreenPosition();
    }

    public void DisableScreensaver()
    {
        disablecounter++;
        if (disablecounter == 1)
        {
            UserActivity();
            screensaver.Stop();
        }
    }

    public void EnableScreensaver()
    {
        disablecounter--;
        if (disablecounter < 0) disablecounter = 0;
        if (disablecounter == 0)
            screensaver.Start();
    }

    /// <summary>Opens the (hidden) settings screen; Back returns to the given screen.</summary>
    public void ShowSettings(string returnpanel, string? page = null)
    {
        if (CurrentPanelTag == "settings")
            return;
        SettingsPanel.ReturnPanel = string.IsNullOrEmpty(returnpanel) ? "overview" : returnpanel;
        SettingsPanel.Load(page);
        ShowTaggedPanel("settings");
    }

    /// <summary>Shows the error panel, as the original did when something failed.</summary>
    public void ShowError(string message)
    {
        GluonApp.ErrorMessage = message;
        ShowTaggedPanel("error");
    }

    // Screensaver kicks in!
    private void screensaver_Tick(object? sender, EventArgs e)
    {
        if (disablecounter == 0 && !savingmode)
        {
            // Return to overview
            ShowTaggedPanel("overview");
            OverviewPanel.ShowTechPanel(0);

            // Darken the screen
            savingmode = true;
            GluonApp.Colors.SetupDarkScheme();
            SetupColors(GluonApp.Colors);
        }
    }

    // Activity checking (the mouse moved?)
    private void activitychecker_Tick(object? sender, EventArgs e)
    {
        if (MouseScreenPosition() != lastmousepos)
            UserActivity();
    }

    private Point MouseScreenPosition()
    {
        try
        {
            return PointToScreen(Mouse.GetPosition(this));
        }
        catch (InvalidOperationException)
        {
            return lastmousepos;
        }
    }

    // Alarms. The original stored alarms but never sounded them; this does: back to the
    // overview, the agenda button flashes with the appointment and the alarm sound loops
    // until the screen is touched.
    private void alarmchecker_Tick(object? sender, EventArgs e)
    {
        GluonApp.Power.Process();
        var now = DateTime.Now;
        var after = lastalarmcheck < now.AddMinutes(-5) ? now.AddMinutes(-5) : lastalarmcheck;
        lastalarmcheck = now;
        try
        {
            var due = AlarmScheduler.DueAlarms(GluonApp.AgendaRepo.GetAll(), after, now);
            if (due.Count > 0)
                StartAlarm(due[^1].DisplayText);
        }
        catch (Exception ex)
        {
            GluonApp.WriteLogLine("Alarm check failed: " + ex.Message);
        }
    }

    private void StartAlarm(string text)
    {
        if (savingmode)
        {
            savingmode = false;
            GluonApp.Colors.SetupNormalScheme();
            SetupColors(GluonApp.Colors);
        }
        ShowTaggedPanel("overview");
        OverviewPanel.ShowAlarm(text);
        GluonApp.Sounds.PlayLoop("alarm");
        alarmactive = true;
        screensaver.Stop();
        screensaver.Start();
    }

    private void StopAlarm()
    {
        alarmactive = false;
        GluonApp.Sounds.Stop("alarm");
        OverviewPanel.ShowAlarm(null);
    }

    /// <summary>Saves the screen (1024 high) as a PNG (used by the smoke test).</summary>
    public void SaveScreenshot(string path)
    {
        panelhost.UpdateLayout();
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(ScreenWidth, ORIG_RES_HEIGHT, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bmp.Render(panelhost);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        using var file = System.IO.File.Create(path);
        encoder.Save(file);
    }

    public bool IsFullscreen => fullscreen;

    public void SetFullscreen(bool on)
    {
        fullscreen = on;
        if (on)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Normal;
            WindowState = WindowState.Maximized;
            Topmost = true;
        }
        else
        {
            Topmost = false;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = WindowState.Normal;
        }
    }

    // Special keypresses
    private void MainWindow_KeyDown(object sender, KeyEventArgs e)
    {
        UserActivity();
        var mods = Keyboard.Modifiers;

        // CTRL+SHIFT+X closes the program (as in the original)
        if (e.Key == Key.X && mods == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            Application.Current.Shutdown();
            e.Handled = true;
        }
        // CTRL+SHIFT+S opens the settings; CTRL+SHIFT+C opens them on the colours (the original's colour dialog)
        else if ((e.Key == Key.S || e.Key == Key.C) && mods == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            ShowSettings(CurrentPanelTag, e.Key == Key.C ? "colours" : null);
            e.Handled = true;
        }
        else if (e.Key == Key.F11)
        {
            SetFullscreen(!fullscreen);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && fullscreen && Keyboard.FocusedElement is not System.Windows.Controls.TextBox)
        {
            SetFullscreen(false);
            e.Handled = true;
        }
    }
}
