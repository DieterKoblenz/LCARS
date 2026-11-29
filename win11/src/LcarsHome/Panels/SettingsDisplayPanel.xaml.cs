#nullable disable
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using LcarsHome.Gluon;

namespace LcarsHome.Panels;

/// <summary>
/// The hidden settings screen (not in the original): every Settings.cfg setting by page, edited with
/// the on-screen keyboard and saved back to Settings.cfg, after which the screens pick them up.
/// Opened from the blank right end of the bar under the overview's clock, or CTRL+SHIFT+S.
/// </summary>
public partial class SettingsDisplayPanel
{
    private const int NUM_ROWS = 8;
    private const int ROW_TOP = 21;
    private const int ROW_STEP = 54;
    private const int ROW_HEIGHT = 48;
    private const int RADAR_W = 500;
    private const int RADAR_H = 512;

    /// <summary>One setting on the screen: its Settings.cfg key, its name and what it does.</summary>
    private sealed record Field(string Key, string Name, string Help, string Default = "");

    private static readonly Dictionary<string, (string title, Field[] fields)> Pages = new()
    {
        ["weather"] = ("Weather Location", new Field[]
        {
            new("buienradar.name", "Place", "Name of your place, shown beside the crosshair on the rain radar.", GluonApp.DefaultHomeName),
            new("buienradar.lat", "Latitude", "Latitude of your home in degrees, for example 50.975. The rain radar crosshair, the rain forecast and the map use it.", "50.975"),
            new("buienradar.lon", "Longitude", "Longitude of your home in degrees, for example 5.865. The rain radar crosshair, the rain forecast and the map use it.", "5.865"),
        }),
        ["radar"] = ("Rain Radar", new Field[]
        {
            new("buienradar.x", "Home X", "Where your home is on the radar picture (500 × 512 pixels), from the left. Empty: worked out from the weather location. Or touch Pick On Radar."),
            new("buienradar.y", "Home Y", "Where your home is on the radar picture (500 × 512 pixels), from the top. Empty: worked out from the weather location. Or touch Pick On Radar."),
            new("buienradar.frameminutes", "Minutes per frame", "Minutes between the pictures of the radar loop.", "5"),
            new("buienradar.url", "Radar address", "Address of the radar animation (GIF). Empty: Buienradar's current animation."),
            new("buienradar.rainurl", "Rain layer address", "The same animation without the map, to see where it rains. Empty: Buienradar's."),
        }),
        ["ns"] = ("NS Train Times", new Field[]
        {
            new("ns.key", "API key", "Your subscription key from apiportal.ns.nl (Ns-App product). Without it the train times stay empty."),
            new("ns.station", "Station", "Code of your station, for example STD for Sittard or UT for Utrecht Centraal."),
            new("ns.walk", "Walking minutes", "Minutes it takes to walk to the station, to see which trains you can still make.", "6"),
        }),
        ["traffic"] = ("Traffic", new Field[]
        {
            new("traffic.route1", "Route 1 sensor", "Waze Travel Time sensor in Home Assistant for the first route, for example sensor.travel_time_work. Empty: no route."),
            new("traffic.name1", "Route 1 name", "Name shown for the first route.", TrafficDisplayPanel.DefaultName(1)),
            new("traffic.route2", "Route 2 sensor", "Waze Travel Time sensor for the second route, for example one from where you are back home. Empty: no route."),
            new("traffic.name2", "Route 2 name", "Name shown for the second route.", TrafficDisplayPanel.DefaultName(2)),
            new("traffic.route3", "Route 3 sensor", "Waze Travel Time sensor for a third route. Empty: no route."),
            new("traffic.name3", "Route 3 name", "Name shown for the third route. Empty: the sensor's name."),
            new("traffic.route4", "Route 4 sensor", "Waze Travel Time sensor for a fourth route. Empty: no route."),
            new("traffic.name4", "Route 4 name", "Name shown for the fourth route. Empty: the sensor's name."),
            new("traffic.jamminutes", "Jam minutes", "Minutes slower than normal (and at least a fifth slower) that count as a traffic jam. Normal is the usual travel time of the last week.", "5"),
        }),
        ["homeassistant"] = ("Home Assistant", new Field[]
        {
            new("homeassistant.url", "Address", "Address of Home Assistant, for example http://homeassistant.local:8123. Empty: no coupling."),
            new("homeassistant.token", "Token", "A long-lived access token (your Home Assistant profile, Security)."),
            new("homeassistant.interval", "Sync seconds", "Seconds between syncs with Home Assistant.", "30"),
            new("homeassistant.notes", "Notes list", "To-do list for the notes, for example todo.lcars_notities. Empty: notes stay local."),
            new("homeassistant.groceries1", "Groceries list 1", "To-do list for groceries list 1. Empty: local only."),
            new("homeassistant.groceries2", "Groceries list 2", "To-do list for groceries list 2. Empty: local only."),
            new("homeassistant.groceries3", "Groceries list 3", "To-do list for groceries list 3. Empty: local only."),
            new("homeassistant.agenda", "Agenda calendar", "The calendar new appointments go to, for example calendar.home."),
            new("homeassistant.calendars", "Calendars shown", "Calendars to show with their colour: calendar.a:pascal, calendar.b:marlies, calendar.c:both"),
        }),
        ["media"] = ("Media", new Field[]
        {
            new("libraryroot", "Library", "Folder of the music and video library. Empty: your Music folder."),
            new("playlistspath", "Playlists", "Folder of the playlists. Empty: Playlists in the library."),
            new("multiplexroot", "Background videos", "Folder of the videos that play behind music. Empty: your Videos folder."),
            new("downloadspath", "Downloads", "Where the browser saves downloads. Empty: your Downloads folder."),
        }),
        ["internet"] = ("Internet", new Field[]
        {
            new("internet.links", "Links", "The link buttons: Name=address; Name=address; ... (up to ten). Empty: the standard links."),
            new("map.lat", "Map latitude", "Centre of the map. Empty: the weather location."),
            new("map.lon", "Map longitude", "Centre of the map. Empty: the weather location."),
            new("map.zoom", "Map zoom", "Zoom level of the map.", "15"),
            new("map.url", "Map address", "Map address with {lat}, {lon} and {zoom}. Empty: OpenStreetMap."),
        }),
        ["system"] = ("System", new Field[]
        {
            new("remote.port", "Web remote port", "Port of the web remote (http://this-computer:port/ on a phone). 0 turns it off.", "8666"),
            new("power.time", "Sleep time", "Every night at this time (for example 01:00) the computer sleeps or shuts down. Empty: never."),
            new("power.action", "Sleep or shutdown", "What happens at the sleep time: sleep or shutdown.", "sleep"),
        }),
        ["colours"] = ("Colours", Enum.GetValues<ColorIndex>().Select(c =>
            new Field("colors." + (int)c, SplitName(c.ToString()), "Colour as #RRGGBB. Default: " + Hex(ColorPalette.Defaults[c]) + ".", Hex(ColorPalette.Defaults[c]))).ToArray()),
    };

    private static readonly string[] PageOrder = ["weather", "radar", "ns", "traffic", "homeassistant", "media", "internet", "system", "colours"];

    private readonly DisplayLabel[] rowlabels = new DisplayLabel[NUM_ROWS];
    private readonly DisplayBar[] rowbars = new DisplayBar[NUM_ROWS];
    private readonly DisplayTextBox[] rowtexts = new DisplayTextBox[NUM_ROWS];
    private readonly DisplayButton pickbutton;
    private readonly Rectangle pickh = new() { Height = 1, Width = RADAR_W, IsHitTestVisible = false };
    private readonly Rectangle pickv = new() { Width = 1, Height = RADAR_H, IsHitTestVisible = false };

    // What is being edited: the setting values by key ("colors.N" for colours)
    private readonly Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> saved = new(StringComparer.OrdinalIgnoreCase);
    private string page = "weather";
    private string pendingpage;
    private int scrolloffset;
    private int selectedrow = -1;
    private bool filling;
    private bool picking;

    public string ReturnPanel { get; set; } = "overview";

    // Constructor
    public SettingsDisplayPanel()
    {
        InitializeComponent();

        for (int i = 0; i < NUM_ROWS; i++)
        {
            int top = ROW_TOP + i * ROW_STEP;
            var label = new DisplayLabel
            {
                Width = 300, Height = ROW_HEIGHT, TabIndex = 15 + i / 3, FontName = "Impact", FontPt = 18,
                TextAlign = ContentAlignment.MiddleRight, TextPadding = new Thickness(0, 0, 10, 0),
                ColorText = ColorIndex.ControlColor1, ColorBackground = ColorIndex.WindowBackground, ClickSound = "",
            };
            Place(label, 32, top);
            var bar = new DisplayBar
            {
                Width = 500, Height = ROW_HEIGHT, TabIndex = 15 + i / 3, ColorNormal = ColorIndex.ControlNormal,
                ImageLeftTop = InterfaceImage.WindowCurveNormal, ScaleLeftTop = 0.5,
                ImageLeftBottom = InterfaceImage.WindowCurveFlipY, ScaleLeftBottom = 0.5,
                ImageRightTop = InterfaceImage.WindowCurveFlipX, ScaleRightTop = 0.5,
                ImageRightBottom = InterfaceImage.WindowCurveFlipXY, ScaleRightBottom = 0.5,
                ScaleFixedWidth = true, ClickSound = "",
            };
            Place(bar, 345, top);
            var text = new DisplayTextBox
            {
                Width = 460, Height = 34, TabIndex = 15 + i / 3, FontName = "Impact", FontPt = 18,
                ColorText = ColorIndex.ControlNormalText, ColorBackground = ColorIndex.ControlNormal,
                Anchor = "Top,Bottom,Left,Right", Tag = i,
            };
            Canvas.SetLeft(text, 20);
            Canvas.SetTop(text, 7);
            bar.Children.Add(text);
            int row = i;
            text.GotKeyboardFocus += (_, _) => SelectRow(row);
            text.TextChanged += (_, _) => RowTextChanged(row);
            bar.PreviewMouseLeftButtonDown += (_, _) => { rowtexts[row].Focus(); rowtexts[row].CaretIndex = rowtexts[row].Text.Length; };
            rowlabels[i] = label;
            rowbars[i] = bar;
            rowtexts[i] = text;
        }

        pickbutton = new DisplayButton
        {
            Width = 500, Height = ROW_HEIGHT, TabIndex = 17, FontName = "Impact", FontPt = 18, Text = "Pick On Radar",
            TextAlign = ContentAlignment.MiddleLeft, TextPadding = new Thickness(20, 0, 0, 0),
            ColorNormal = ColorIndex.ControlColor3, ColorText = ColorIndex.ControlNormalText,
            ImageLeftTop = InterfaceImage.WindowCurveNormal, ScaleLeftTop = 0.5,
            ImageLeftBottom = InterfaceImage.WindowCurveFlipY, ScaleLeftBottom = 0.5,
            ImageRightTop = InterfaceImage.WindowCurveFlipX, ScaleRightTop = 0.5,
            ImageRightBottom = InterfaceImage.WindowCurveFlipXY, ScaleRightBottom = 0.5,
            ScaleFixedWidth = true, ClickSound = "207", Visible = false,
        };
        Place(pickbutton, 345, ROW_TOP);
        pickbutton.Click += pickbutton_Click;

        radarpick.Children.Add(pickh);
        radarpick.Children.Add(pickv);
        radarpick.MouseLeftButtonDown += radarpick_MouseLeftButtonDown;
    }

    private void Place(UIElement e, int left, int top)
    {
        Canvas.SetLeft(e, left);
        Canvas.SetTop(e, top);
        Children.Add(e);
    }

    /// <summary>Reads the current settings; shows the given page (or the one shown last).</summary>
    public void Load(string startpage)
    {
        pendingpage = startpage;
    }

    public override void OnShow()
    {
        values.Clear();
        foreach (var (key, value) in GluonApp.Settings)
            values[key] = value;
        foreach (var c in Enum.GetValues<ColorIndex>())
            values["colors." + (int)c] = Hex(GluonApp.Colors.Normal(c));
        saved.Clear();
        foreach (var (key, value) in values)
            saved[key] = value;

        picking = false;
        ShowPage(pendingpage != null && Pages.ContainsKey(pendingpage) ? pendingpage : page, focus: false);
        pendingpage = null;
        base.OnShow();
    }

    public override void SetupColors(ColorPalette c)
    {
        base.SetupColors(c);
        pickh.Fill = pickv.Fill = c.Brush(ColorIndex.WindowText);
    }

    private void ShowPage(string name, bool focus = true)
    {
        page = name;
        scrolloffset = 0;
        selectedrow = -1;
        picking = false;
        titlelabel.Text = "SETTINGS  •  " + Pages[name].title.ToUpperInvariant();
        foreach (var b in new[] { weatherbutton, radarbutton, nsbutton, trafficbutton, habutton, mediabutton, internetbutton, systembutton, coloursbutton })
        {
            b.ColorNormal = (string)b.Tag == name ? ColorIndex.ControlColor2 : ColorIndex.ControlNormal;
            b.SetupColors(GluonApp.Colors);
        }
        FillRows();
        ShowEditor();
        helplabel.Text = name == "colours"
            ? "THE COLOURS OF THE SCREENS. SELECT ONE TO CHANGE IT (#RRGGBB)."
            : "SELECT A SETTING TO CHANGE IT.  EMPTY MEANS THE DEFAULT.";
        if (focus)
            Keyboard.ClearFocus();
    }

    private Field[] Fields => Pages[page].fields;

    // Fills the rows from the scroll offset
    private void FillRows()
    {
        filling = true;
        var fields = Fields;
        for (int i = 0; i < NUM_ROWS; i++)
        {
            int index = i + scrolloffset;
            bool show = index < fields.Length;
            rowlabels[i].Visible = show;
            rowbars[i].Visible = show;
            if (show)
            {
                rowlabels[i].Text = fields[index].Name;
                rowtexts[i].Text = values.TryGetValue(fields[index].Key, out var v) ? v : "";
                SetRowColor(i, index == selectedrow);
            }
        }

        // The radar page has the Pick button under its settings
        int pickrow = fields.Length - scrolloffset;
        pickbutton.Visible = page == "radar" && pickrow >= 0 && pickrow < NUM_ROWS;
        if (pickbutton.Visible)
            Canvas.SetTop(pickbutton, ROW_TOP + pickrow * ROW_STEP);

        mainup.Enabled = scrolloffset > 0;
        maindown.Enabled = scrolloffset < fields.Length - NUM_ROWS;
        mainup.SetupColors(GluonApp.Colors);
        maindown.SetupColors(GluonApp.Colors);
        filling = false;
    }

    private void SetRowColor(int row, bool selected)
    {
        var color = selected ? ColorIndex.ControlColor2 : ColorIndex.ControlNormal;
        rowbars[row].ColorNormal = color;
        rowtexts[row].ColorBackground = color;
        rowbars[row].SetupColors(GluonApp.Colors);
        rowtexts[row].SetupColors(GluonApp.Colors);
    }

    private void SelectRow(int row)
    {
        int index = row + scrolloffset;
        if (index >= Fields.Length)
            return;
        if (picking)
        {
            picking = false;
            ShowEditor();
        }
        selectedrow = index;
        for (int i = 0; i < NUM_ROWS; i++)
            if (rowbars[i].Visible)
                SetRowColor(i, i + scrolloffset == selectedrow);
        var f = Fields[index];
        helplabel.Text = f.Help + (f.Default.Length > 0 && page != "colours" ? "  Default: " + f.Default + "." : "");
        GluonApp.UserActivity();
    }

    private void RowTextChanged(int row)
    {
        if (filling)
            return;
        int index = row + scrolloffset;
        if (index < Fields.Length)
            values[Fields[index].Key] = rowtexts[row].Text;
    }

    // Keyboard and help, or the radar to pick the home location on
    private void ShowEditor()
    {
        helplabel.Visible = !picking;
        keyboard.Visible = !picking;
        radarpick.Visible = picking;
        picklabel.Visible = picking;
        defaultbutton.Enabled = !picking;
        defaultbutton.SetupColors(GluonApp.Colors);
    }

    // Pick on radar
    private void pickbutton_Click(object sender, EventArgs e)
    {
        Keyboard.ClearFocus();
        selectedrow = -1;
        FillRows();
        var image = GluonApp.MainWindow?.BuienradarPanel.LatestImage;
        radarpick.Image = image;
        picklabel.Text = image != null
            ? "TOUCH YOUR HOME\r\nON THE RADAR"
            : "THE RADAR PICTURE\r\nIS NOT LOADED YET\r\n\r\nTRY AGAIN IN A\r\nMOMENT";
        picking = true;
        ShowEditor();
        MoveMarker();
    }

    private void radarpick_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (radarpick.Image == null)
            return;
        GluonApp.UserActivity();
        var p = e.GetPosition(radarpick);
        int x = Math.Clamp((int)(p.X * RADAR_W / radarpick.ActualWidth), 0, RADAR_W - 1);
        int y = Math.Clamp((int)(p.Y * RADAR_H / radarpick.ActualHeight), 0, RADAR_H - 1);
        values["buienradar.x"] = x.ToString(CultureInfo.InvariantCulture);
        values["buienradar.y"] = y.ToString(CultureInfo.InvariantCulture);
        GluonApp.Sounds.Play("211");
        FillRows();
        MoveMarker();
        e.Handled = true;
    }

    // The crosshair on the pick radar, at the home location being edited
    private void MoveMarker()
    {
        var (dx, dy) = BuienradarDisplayPanel.Location;
        int x = int.TryParse(values.GetValueOrDefault("buienradar.x"), out var vx) ? vx : dx;
        int y = int.TryParse(values.GetValueOrDefault("buienradar.y"), out var vy) ? vy : dy;
        double sx = radarpick.Width / RADAR_W, sy = radarpick.Height / RADAR_H;
        pickh.Width = radarpick.Width;
        pickv.Height = radarpick.Height;
        Canvas.SetLeft(pickh, 0);
        Canvas.SetTop(pickh, y * sy);
        Canvas.SetLeft(pickv, x * sx);
        Canvas.SetTop(pickv, 0);
        WideLayout.Forget(pickh);
        WideLayout.Forget(pickv);
    }

    // Page buttons
    private void pagebutton_Click(object sender, EventArgs e)
    {
        ShowPage((string)((DisplayButton)sender).Tag);
    }

    private void mainup_Click(object sender, EventArgs e)
    {
        if (scrolloffset > 0)
        {
            scrolloffset = Math.Max(0, scrolloffset - NUM_ROWS / 2);
            Keyboard.ClearFocus();
            FillRows();
        }
    }

    private void maindown_Click(object sender, EventArgs e)
    {
        if (scrolloffset < Fields.Length - NUM_ROWS)
        {
            scrolloffset = Math.Min(Fields.Length - NUM_ROWS, scrolloffset + NUM_ROWS / 2);
            Keyboard.ClearFocus();
            FillRows();
        }
    }

    // Empties the selected setting, so the default is used
    private void defaultbutton_Click(object sender, EventArgs e)
    {
        if (selectedrow < 0 || selectedrow >= Fields.Length)
            return;
        var f = Fields[selectedrow];
        values[f.Key] = page == "colours" ? f.Default : "";
        FillRows();
        int row = selectedrow - scrolloffset;
        if (row >= 0 && row < NUM_ROWS)
            rowtexts[row].Focus();
    }

    private void savebutton_Click(object sender, EventArgs e)
    {
        // Colours: only when one changed, and all must be valid
        Dictionary<int, int> colors = null;
        var colorkeys = Enum.GetValues<ColorIndex>().Select(c => "colors." + (int)c).ToArray();
        if (colorkeys.Any(k => !string.Equals(values[k].Trim(), saved[k], StringComparison.OrdinalIgnoreCase)))
        {
            colors = new Dictionary<int, int>();
            foreach (var c in Enum.GetValues<ColorIndex>())
            {
                if (!TryParseHex(values["colors." + (int)c], out var rgb))
                {
                    ShowPage("colours");
                    helplabel.Text = "THE COLOUR OF " + SplitName(c.ToString()).ToUpperInvariant() + " IS NOT A COLOUR. USE #RRGGBB, FOR EXAMPLE #FF8000.";
                    GluonApp.Sounds.Play("214");
                    return;
                }
                colors[(int)c] = unchecked((int)0xFF000000) | rgb;
            }
        }

        var settings = values.Where(kv => !kv.Key.StartsWith("colors.", StringComparison.OrdinalIgnoreCase))
            .Where(kv => !string.Equals(kv.Value.Trim(), saved.GetValueOrDefault(kv.Key, "").Trim(), StringComparison.Ordinal))
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        try
        {
            GluonApp.SaveSettings(settings, colors);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            helplabel.Text = "COULD NOT SAVE THE SETTINGS: " + ex.Message;
            GluonApp.Sounds.Play("214");
            return;
        }

        foreach (var (key, value) in values)
            saved[key] = value.Trim();
        picking = false;
        ShowEditor();
        helplabel.Text = settings.Count == 0 && colors == null
            ? "NOTHING CHANGED."
            : "SETTINGS SAVED TO " + GluonApp.SettingsSaveFile.ToUpperInvariant();
    }

    private void backbutton_Click(object sender, EventArgs e)
    {
        Keyboard.ClearFocus();
        var back = string.IsNullOrEmpty(ReturnPanel) || ReturnPanel == "settings" ? "overview" : ReturnPanel;
        GluonApp.MainWindow.ShowTaggedPanel(back);
    }

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static bool TryParseHex(string s, out int rgb)
    {
        s = (s ?? "").Trim().TrimStart('#');
        return int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb) && s.Length == 6;
    }

    // "ControlColorPascal" becomes "Control Color Pascal"
    private static string SplitName(string name) =>
        System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z0-9])([A-Z0-9])", " $1");
}
