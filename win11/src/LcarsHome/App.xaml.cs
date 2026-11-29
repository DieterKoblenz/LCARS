using System.IO;
using System.Windows;
using System.Windows.Threading;
using LcarsHome.Core.Data;
using LcarsHome.Gluon;

namespace LcarsHome;

public partial class App : Application
{
    private WebRemote? remote;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // --db <path> keeps the database somewhere else (e.g. a synced folder).
        // The original ran full screen; --windowed starts in a window (F11 toggles).
        var dbPath = LcarsDatabase.DefaultPath;
        var fullscreen = true;
        var smokeTest = false;
        for (int i = 0; i < e.Args.Length; i++)
        {
            var arg = e.Args[i];
            if (arg.Equals("--windowed", StringComparison.OrdinalIgnoreCase))
                fullscreen = false;
            else if (arg.Equals("--kiosk", StringComparison.OrdinalIgnoreCase))
                fullscreen = true;
            else if (arg.Equals("--smoke-test", StringComparison.OrdinalIgnoreCase))
                smokeTest = true;
            else if (arg.Equals("--db", StringComparison.OrdinalIgnoreCase) && i + 1 < e.Args.Length)
                dbPath = e.Args[++i];
        }

        GluonApp.SmokeTest = smokeTest;
        try
        {
            // The smoke test works on example data and never touches Home Assistant.
            GluonApp.Initialize(dbPath, coupleHomeAssistant: !smokeTest);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open the database at {dbPath}:\n\n{ex.Message}", "LCARS", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        DispatcherUnhandledException += (_, ex) =>
        {
            GluonApp.WriteLogLine(ex.Exception.ToString());
            if (smokeTest)
            {
                File.WriteAllText("smoke-test.log", ex.Exception.ToString());
                ex.Handled = true;
                Shutdown(1);
                return;
            }
            // Like the original: show the System Failure panel instead of crashing.
            ex.Handled = true;
            GluonApp.MainWindow?.ShowError(ex.Exception.GetType().Name + ": " + ex.Exception.Message);
        };

        var window = new MainWindow();
        MainWindow = window;
        if (fullscreen && !smokeTest)
            window.SetFullscreen(true);
        window.Show();

        if (smokeTest)
            RunSmokeTest(window);
        else
        {
            remote = WebRemote.Start();
            GluonApp.SettingsChanged += () =>
            {
                // Another port for the web remote: start it again on the new one
                var port = int.TryParse(GluonApp.Setting("remote.port", "8666"), out var p) ? p : 0;
                if ((remote?.Port ?? 0) != port)
                {
                    remote?.Dispose();
                    remote = WebRemote.Start();
                }
            };
        }
    }

    /// <summary>
    /// Used by CI: shows every panel and lets the build-up animation run, so errors that only
    /// happen at runtime fail the build.
    /// </summary>
    private async void RunSmokeTest(MainWindow window)
    {
        try
        {
            SeedSmokeTestData();
            var t = DateTime.Today.AddHours(DateTime.Now.Hour).AddMinutes(DateTime.Now.Minute);
            window.TreintijdenPanel.ShowExample(new List<LcarsHome.Core.Trains.NsDeparture>
            {
                new(t.AddMinutes(4), t.AddMinutes(4), "Roermond", "3b", "3b", "Intercity", false, []),
                new(t.AddMinutes(9), t.AddMinutes(12), "Heerlen", "1", "2", "Sprinter", false, []),
                new(t.AddMinutes(17), t.AddMinutes(17), "Eindhoven Centraal", "3a", "3a", "Intercity", false,
                    [new("Rijdt niet verder dan Weert", true)]),
                new(t.AddMinutes(24), t.AddMinutes(24), "Maastricht", "4", "4", "Sprinter", true, []),
                new(t.AddMinutes(34), t.AddMinutes(34), "Alkmaar", "3b", "3b", "Intercity", false, []),
                new(t.AddMinutes(36), t.AddMinutes(36), "Heerlen", "", "", "Snelbus ipv trein", false, []),
                new(t.AddMinutes(38), t.AddMinutes(38), "Heerlen", "", "", "Stopbus ipv trein", false,
                    [new("Werkzaamheden tussen Sittard en Heerlen", false)]),
            });
            // Example routes (made-up places): one jam, one free, one without history yet
            static LcarsHome.Core.Traffic.TravelRoute Route(string name, double min, double km, string roads) =>
                new("sensor.example_" + name.Replace(' ', '_').ToLowerInvariant(), name, min, km, roads, "52.37,4.89", "52.09,5.12", DateTime.Now.AddMinutes(-2));
            window.TrafficPanel.ShowExample(new List<LcarsHome.Core.Traffic.TravelReport>
            {
                new(Route("To Work", 41.4, 33.5, "S100 - Centrum; A10; A2 - E35"), 27.2),
                new(Route("Back Home", 12.6, 9.8, "A2 - E35; N201"), 12.1),
                new(Route("Schiphol", 24.9, 27.0, "A10; A4 - E19"), null),
            });
            // The original 5:4 screen, then 16:9 widescreen (1820×1024).
            foreach (var (width, folder) in new[] { (1280, "screenshots"), (1820, Path.Combine("screenshots", "wide")) })
            {
            window.SetScreenWidth(width, force: true);
            foreach (var tag in window.PanelTags.Where(t => t != "error").Append("overview"))
            {
                // Set up the editors the way the screens that open them do
                if (tag == "agendaday")
                {
                    window.AgendaDayPanel.ReturnPanel = "agenda";
                    window.AgendaDayPanel.SetupDay(DateTime.Today);
                }
                else if (tag == "transferobex")
                {
                    window.ObexTransferPanel.TransferSingleObject(new TransferObject
                    {
                        Filename = "Boodschappen.txt", MimeType = "text/plain", Data = new byte[1234],
                    });
                }
                else if (tag == "agendaitem")
                {
                    window.AgendaItemPanel.ReturnPanel = "agenda";
                    window.AgendaItemPanel.SetupDate(DateTime.Today);
                }
                window.ShowTaggedPanel(tag);
                if (!string.Equals(window.CurrentPanelTag, tag, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Panel '{tag}' did not show.");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await Task.Delay(1500);
                window.SaveScreenshot(Path.Combine(folder, tag + ".png"));
            }
            }
            // The settings screen on two more pages
            foreach (var page in new[] { "radar", "ns", "traffic" })
            {
                window.ShowTaggedPanel("overview");
                window.ShowSettings("overview", page);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await Task.Delay(1500);
                window.SaveScreenshot(Path.Combine("screenshots", "wide", "settings-" + page + ".png"));
            }
            window.ShowTaggedPanel("overview");
            window.OverviewPanel.ShowTechPanel(1);
            await Task.Delay(500);
            window.SetFullscreen(true);
            await Task.Delay(300);
            window.SetFullscreen(false);

            // A 16:9 window must give wide screens without forcing it (this broke on a 4K monitor)
            window.WindowState = WindowState.Normal;
            window.Width = 1000;
            window.Height = 560;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Task.Delay(300);
            window.FollowWindow();
            if (window.ScreenWidth < 1500)
                throw new InvalidOperationException($"A 1000×560 window was laid out {window.ScreenWidth} wide.");
            File.WriteAllText("smoke-test.log", "OK");
            Shutdown(0);
        }
        catch (Exception ex)
        {
            File.WriteAllText("smoke-test.log", ex.ToString());
            Shutdown(1);
        }
    }

    /// <summary>Some example data, so the smoke test screenshots show filled screens.</summary>
    private static void SeedSmokeTestData()
    {
        var today = DateTime.Today;
        void Agenda(string text, DateTime start, double hours, ColorIndex color, Core.Models.Recurrence recur = Core.Models.Recurrence.None) =>
            GluonApp.AgendaRepo.Save(new Core.Models.AgendaItem
            {
                Description = text, Start = start, Duration = TimeSpan.FromHours(hours),
                ColorIndex = (int)color, Recurrence = recur, AlarmMinutesBefore = 5,
            });
        Agenda("Pascal Tandarts", today.AddHours(9.5), 1, ColorIndex.ControlColorPascal);
        Agenda("Boodschappen", today.AddHours(14), 1, ColorIndex.WindowText);
        Agenda("Marlies Yoga", today.AddDays(1).AddHours(19), 1.5, ColorIndex.ControlColorMarlies, Core.Models.Recurrence.Weekly);
        Agenda("Verjaardag Oma", today.AddDays(2).AddYears(-80), 24, ColorIndex.ControlColorAffirmative, Core.Models.Recurrence.Annually);
        Agenda("Vuilnis buiten zetten", today.AddDays(3).AddHours(20), 0.5, ColorIndex.WindowText, Core.Models.Recurrence.Weekly);

        foreach (var text in new[] { "Lamp in de gang vervangen", "Verf kopen\nwit, 2 liter", "Garage bellen over APK" })
            GluonApp.NotesRepo.Save(new Core.Models.Note { Text = text });

        foreach (var (name, count) in new[] { ("Melk", 2), ("Brood", 1), ("Kaas", 1), ("Appels", 6), ("Koffie", 1) })
            GluonApp.GroceriesRepo.Set(name, 0, count, countUse: true);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        remote?.Dispose();
        GluonApp.Sounds.Dispose();
        base.OnExit(e);
    }
}
