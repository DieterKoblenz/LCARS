using System.IO;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls.Primitives;
using LcarsHome.Core.Data;
using LcarsHome.Services;

namespace LcarsHome;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // --db <path> lets you keep the database somewhere else (e.g. a synced folder).
        var dbPath = LcarsDatabase.DefaultPath;
        var kiosk = false;
        var smokeTest = false;
        for (int i = 0; i < e.Args.Length; i++)
        {
            if (string.Equals(e.Args[i], "--kiosk", StringComparison.OrdinalIgnoreCase))
                kiosk = true;
            else if (string.Equals(e.Args[i], "--smoke-test", StringComparison.OrdinalIgnoreCase))
                smokeTest = true;
            else if (string.Equals(e.Args[i], "--db", StringComparison.OrdinalIgnoreCase) && i + 1 < e.Args.Length)
                dbPath = e.Args[++i];
        }

        try
        {
            AppServices.Initialize(dbPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open the database at {dbPath}:\n\n{ex.Message}", "LCARS", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        // Every button gives the classic short LCARS beep, like the original.
        EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent,
            new RoutedEventHandler((_, _) => AppServices.Sounds.Play(SoundService.Click)));

        if (smokeTest)
            DispatcherUnhandledException += (_, ex) =>
            {
                File.WriteAllText("smoke-test.log", ex.Exception.ToString());
                ex.Handled = true;
                Shutdown(1);
            };

        var window = new MainWindow();
        if (kiosk)
            window.SetFullscreen(true);
        window.Show();

        if (smokeTest)
            RunSmokeTest(window);
    }

    /// <summary>
    /// Used by CI: opens every page once so XAML or binding errors that only show at runtime fail the build.
    /// </summary>
    private async void RunSmokeTest(MainWindow window)
    {
        try
        {
            foreach (var tag in new[] { "agenda", "notes", "groceries", "radar", "overview" })
            {
                window.Navigate(tag);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await Task.Delay(500);
            }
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
        AppServices.Sounds?.Dispose();
        base.OnExit(e);
    }
}
