using System.IO;
using System.Windows;
using System.Windows.Threading;
using LcarsHome.Core.Data;
using LcarsHome.Gluon;

namespace LcarsHome;

public partial class App : Application
{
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

        try
        {
            GluonApp.Initialize(dbPath);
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
    }

    /// <summary>
    /// Used by CI: shows every panel and lets the build-up animation run, so errors that only
    /// happen at runtime fail the build.
    /// </summary>
    private async void RunSmokeTest(MainWindow window)
    {
        try
        {
            foreach (var tag in window.PanelTags.Where(t => t != "error").Append("overview"))
            {
                window.ShowTaggedPanel(tag);
                if (!string.Equals(window.CurrentPanelTag, tag, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Panel '{tag}' did not show.");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await Task.Delay(1500);
                window.SaveScreenshot(Path.Combine("screenshots", tag + ".png"));
            }
            window.OverviewPanel.ShowTechPanel(1);
            await Task.Delay(500);
            window.SetFullscreen(true);
            await Task.Delay(300);
            window.SetFullscreen(false);
            File.WriteAllText("smoke-test.log", "OK");
            Shutdown(0);
        }
        catch (Exception ex)
        {
            File.WriteAllText("smoke-test.log", ex.ToString());
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        GluonApp.Sounds.Dispose();
        base.OnExit(e);
    }
}
