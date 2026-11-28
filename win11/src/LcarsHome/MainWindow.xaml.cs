using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using LcarsHome.Core.Models;
using LcarsHome.Services;
using LcarsHome.Views;

namespace LcarsHome;

public partial class MainWindow : Window
{
    private readonly Dictionary<string, Func<UserControl>> factories = new()
    {
        ["overview"] = () => new OverviewView(),
        ["agenda"] = () => new AgendaView(),
        ["notes"] = () => new NotesView(),
        ["groceries"] = () => new GroceriesView(),
        ["radar"] = () => new RadarView(),
    };
    private readonly Dictionary<string, UserControl> pages = new();
    private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly AlarmMonitor alarms = new();
    private readonly Queue<AgendaOccurrence> pendingAlarms = new();
    private bool fullscreen;

    public MainWindow()
    {
        InitializeComponent();

        clock.Tick += (_, _) => UpdateClock();
        clock.Start();
        UpdateClock();

        alarms.AlarmDue += OnAlarmDue;
        alarms.Start();

        StatusCode.Text = $"{Environment.MachineName.ToUpperInvariant()}";
        NavOverview.IsChecked = true;

        SourceInitialized += (_, _) => UseDarkTitleBar();
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        ClockText.Text = now.ToString("HH:mm:ss", CultureInfo.CurrentCulture);
        DateText.Text = now.ToString("dddd d MMMM yyyy", CultureInfo.CurrentCulture).ToUpper(CultureInfo.CurrentCulture);
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag })
            Navigate(tag);
    }

    public void Navigate(string tag)
    {
        if (!pages.TryGetValue(tag, out var page))
        {
            page = factories[tag]();
            pages[tag] = page;
        }
        PageHost.Content = page;
        if (page is IPage p)
        {
            PageTitle.Text = p.Title.ToUpperInvariant();
            p.Refresh();
        }
    }

    public void SetFullscreen(bool on)
    {
        fullscreen = on;
        if (on)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Normal; // toggling via Normal makes Maximized cover the taskbar
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = WindowState.Normal;
        }
        FullscreenButton.Content = on ? "Windowed" : "Full screen";
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            SetFullscreen(!fullscreen);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && fullscreen && AlarmOverlay.Visibility != Visibility.Visible)
        {
            SetFullscreen(false);
            e.Handled = true;
        }
    }

    private void Fullscreen_Click(object sender, RoutedEventArgs e) => SetFullscreen(!fullscreen);

    private void Sound_Click(object sender, RoutedEventArgs e)
    {
        AppServices.Sounds.Enabled = !AppServices.Sounds.Enabled;
        SoundButton.Content = AppServices.Sounds.Enabled ? "Sound on" : "Sound off";
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void OnAlarmDue(AgendaOccurrence occ)
    {
        pendingAlarms.Enqueue(occ);
        if (AlarmOverlay.Visibility != Visibility.Visible)
            ShowNextAlarm();
    }

    private void ShowNextAlarm()
    {
        if (!pendingAlarms.TryDequeue(out var occ))
        {
            AlarmOverlay.Visibility = Visibility.Collapsed;
            AppServices.Sounds.StopLoop();
            return;
        }
        AlarmText.Text = occ.DisplayText;
        AlarmTime.Text = occ.Start.ToString("dddd d MMMM, HH:mm", CultureInfo.CurrentCulture);
        AlarmOverlay.Visibility = Visibility.Visible;
        AppServices.Sounds.PlayLoop(SoundService.Alarm);
        if (WindowState == WindowState.Minimized)
            WindowState = fullscreen ? WindowState.Maximized : WindowState.Normal;
        Activate();
    }

    private void AcknowledgeAlarm_Click(object sender, RoutedEventArgs e) => ShowNextAlarm();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    private void UseDarkTitleBar()
    {
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        int on = 1;
        try
        {
            DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
        }
        catch (DllNotFoundException)
        {
        }
    }
}
