using System.IO;
using LcarsHome.Core.Data;

namespace LcarsHome.Gluon;

/// <summary>
/// The original's static General class: the palette, sounds, data managers, the main window,
/// access state and the warning/info flash timers (400 and 800 ms) that flashing buttons follow.
/// </summary>
public static class GluonApp
{
    private static GTimer? warningFlasher;
    private static GTimer? infoFlasher;

    public static ColorPalette Colors { get; private set; } = new();
    public static Sounds Sounds { get; private set; } = Sounds.None;
    public static MainWindow? MainWindow { get; set; }

    public static LcarsDatabase Database { get; private set; } = null!;
    public static AgendaRepository AgendaRepo { get; private set; } = null!;
    public static NotesRepository NotesRepo { get; private set; } = null!;
    public static GroceriesRepository GroceriesRepo { get; private set; } = null!;
    public static AgendaManager Agenda { get; private set; } = null!;
    public static NotesManager Notes { get; private set; } = null!;
    public static GroceriesManager Groceries { get; private set; } = null!;

    /// <summary>The Home Assistant coupling, or null when Settings.cfg doesn't configure one.</summary>
    public static HomeAssistantLink? HomeAssistant { get; private set; }

    public static PowerManager Power { get; } = new();
    public static ScreenDisplay Display { get; } = new();
    public static BluetoothManager Bluetooth { get; } = new();

    /// <summary>Settings.cfg values other than colours (e.g. "buienradar.url").</summary>
    public static IReadOnlyDictionary<string, string> Settings { get; private set; } = new Dictionary<string, string>();

    public static bool AccessEnabled { get; set; }
    public static bool AppRunning { get; set; }
    /// <summary>The CI smoke test: no browser, network services or Home Assistant.</summary>
    public static bool SmokeTest { get; set; }

    private static string? errorMessage;
    /// <summary>Like the original, only the first error message is kept until it is cleared.</summary>
    public static string? ErrorMessage
    {
        get => errorMessage;
        set { if (string.IsNullOrEmpty(errorMessage) || value == null) errorMessage = value; }
    }

    public static bool WarningFlashState { get; private set; }
    public static bool InfoFlashState { get; private set; }
    public static event VoidEventHandler? FlashWarning;
    public static event VoidEventHandler? FlashInfo;

    /// <summary>Folder for the database and Settings.cfg: %LocalAppData%\LcarsHome.</summary>
    public static string SettingsPath => Path.GetDirectoryName(LcarsDatabase.DefaultPath)!;

    public static void Initialize(string dbPath, bool coupleHomeAssistant = true)
    {
        Database = new LcarsDatabase(dbPath);
        AgendaRepo = new AgendaRepository(Database);
        NotesRepo = new NotesRepository(Database);
        GroceriesRepo = new GroceriesRepository(Database);
        Agenda = new AgendaManager(AgendaRepo);
        Notes = new NotesManager(NotesRepo);
        Groceries = new GroceriesManager(GroceriesRepo);

        // Settings.cfg next to the exe, then in the settings folder (the later one wins).
        var cfgFiles = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Settings.cfg"),
            Path.Combine(SettingsPath, "Settings.cfg"),
        };
        Colors = ColorPalette.Load(cfgFiles);
        Settings = SettingsFile.LoadValues(cfgFiles);
        Sounds = new Sounds();
        if (coupleHomeAssistant)
            HomeAssistant = HomeAssistantLink.FromSettings(Settings, Database);

        warningFlasher = new GTimer(400);
        warningFlasher.Tick += (_, _) => { WarningFlashState = !WarningFlashState; FlashWarning?.Invoke(); };
        warningFlasher.Start();
        infoFlasher = new GTimer(800);
        infoFlasher.Tick += (_, _) => { InfoFlashState = !InfoFlashState; FlashInfo?.Invoke(); };
        infoFlasher.Start();
        AppRunning = true;
    }

    /// <summary>Root folder of the media library (Settings.cfg: libraryroot; default: the Music folder).</summary>
    public static string LibraryRoot
    {
        get
        {
            var root = Setting("libraryroot", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        }
    }

    /// <summary>Playlists (*.m3u) live in Playlists under the library root, as in the original.</summary>
    public static string PlaylistsPath
    {
        get
        {
            var p = Setting("playlistspath", Path.Combine(LibraryRoot, "Playlists"));
            try { Directory.CreateDirectory(p); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return p;
        }
    }

    /// <summary>Videos that can play (muted) behind music (Settings.cfg: multiplexroot).</summary>
    public static string MultiplexRoot => Setting("multiplexroot", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));

    /// <summary>Where the browser saves downloads (Settings.cfg: downloadspath; default: the Downloads folder).</summary>
    public static string DownloadsPath
    {
        get
        {
            var p = Setting("downloadspath", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            try { Directory.CreateDirectory(p); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
        }
    }

    public static string Setting(string key, string fallback) =>
        Settings.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;

    /// <summary>Tells the Home Assistant coupling something changed here.</summary>
    public static void DataChanged() => HomeAssistant?.RequestSync();

    public static void UserActivity() => MainWindow?.UserActivity();

    public static void WriteLogLine(string line)
    {
        try
        {
            Directory.CreateDirectory(SettingsPath);
            File.AppendAllText(Path.Combine(SettingsPath, "Log.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
    }
}
