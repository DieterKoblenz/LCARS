using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace LcarsHome.Gluon;

/// <summary>
/// The original's DisplayManager with its "on screen" process: shows video full screen on a second
/// monitor (the TV), while the LCARS screen keeps the controls. Without a second monitor it uses
/// the main one, on top of LCARS; touching it goes back.
/// </summary>
public sealed class ScreenDisplay
{
    private Window? window;
    private MediaHost? player;
    private MediaHost? muxplayer;
    private readonly GTimer positiontimer = new(1000);

    public event Action? MediaEnded;
    public event Action<int>? MediaLength;
    public event Action<int>? MediaPosition;

    public bool HasSecondScreen => NativeMonitors.All().Count > 1;

    public ScreenDisplay()
    {
        positiontimer.Tick += (_, _) =>
        {
            if (player == null)
                return;
            MediaLength?.Invoke((int)player.currentMedia.duration);
            MediaPosition?.Invoke((int)player.Ctlcontrols.currentPosition);
        };
    }

    private Window Open()
    {
        if (window != null)
            return window;
        var monitors = NativeMonitors.All();
        var target = monitors.Count > 1 ? monitors[1].bounds : monitors.FirstOrDefault().bounds;
        var w = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Background = Brushes.Black,
            ShowInTaskbar = false,
            Topmost = monitors.Count <= 1,
            Title = "LCARS screen",
            WindowStartupLocation = WindowStartupLocation.Manual,
        };
        // Monitor bounds are in device pixels; place it there and maximize once shown.
        w.SourceInitialized += (_, _) =>
        {
            var src = PresentationSource.FromVisual(w);
            var m = src?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            var tl = m.Transform(target.TopLeft);
            w.Left = tl.X;
            w.Top = tl.Y;
            w.WindowState = WindowState.Maximized;
        };
        w.Left = target.Left;
        w.Top = target.Top;
        w.Width = Math.Max(320, target.Width);
        w.Height = Math.Max(240, target.Height);
        if (monitors.Count <= 1)
        {
            // On the only screen, a touch goes back to LCARS
            w.PreviewMouseDown += (_, e) =>
            {
                e.Handled = true;
                if (player != null)
                    GluonApp.MainWindow?.MediaPlayerPanel.ScreenOff();
                else
                    ShowNothing();
            };
        }
        w.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape) ShowNothing(); };
        w.Content = new Grid();
        w.Show();
        window = w;
        return w;
    }

    private MediaHost NewPlayer(Window w)
    {
        var host = new MediaHost();
        var grid = (Grid)w.Content;
        var canvas = new Canvas();
        canvas.Children.Add(host);
        grid.Children.Add(canvas);
        grid.SizeChanged += (_, _) => { host.Width = grid.ActualWidth; host.Height = grid.ActualHeight; };
        host.Width = w.ActualWidth > 0 ? w.ActualWidth : w.Width;
        host.Height = w.ActualHeight > 0 ? w.ActualHeight : w.Height;
        return host;
    }

    /// <summary>Plays a file on the screen from a position (seconds), optionally over a muted looping video.</summary>
    public void ShowMediaPlayer(string? file, int startpos, string? muxfile)
    {
        var w = Open();
        if (player == null)
        {
            muxplayer = NewPlayer(w);
            player = NewPlayer(w);
            player.PlayStateChange += (_, e) =>
            {
                if (e.newState == (int)WMPPlayState.wmppsMediaEnded)
                    MediaEnded?.Invoke();
            };
        }
        if (string.IsNullOrEmpty(file))
            return;

        bool mux = !string.IsNullOrEmpty(muxfile);
        muxplayer!.Visible = mux;
        player.Visible = !mux;
        if (mux)
        {
            muxplayer.settings.volume = 0;
            muxplayer.settings.playCount = 99999999;
            if (muxplayer.URL != muxfile)
                muxplayer.URL = muxfile!;
        }
        else
            muxplayer.close();
        player.settings.volume = 100;
        player.URL = file;
        player.Ctlcontrols.currentPosition = startpos;
        player.Ctlcontrols.play();
        positiontimer.Start();
    }

    public void Pause() => player?.Ctlcontrols.pause();
    public void Resume() => player?.Ctlcontrols.play();
    public void Seek(int seconds) { if (player != null) player.Ctlcontrols.currentPosition = seconds; }

    public void Stop()
    {
        positiontimer.Stop();
        player?.close();
        muxplayer?.close();
    }

    /// <summary>Closes the screen.</summary>
    public void ShowNothing()
    {
        Stop();
        player?.Dispose();
        muxplayer?.Dispose();
        player = null;
        muxplayer = null;
        window?.Close();
        window = null;
    }

    /// <summary>Shows any content full screen (the internet panel's video).</summary>
    public void ShowContent(UIElement content)
    {
        ShowNothing();
        var w = Open();
        ((Grid)w.Content).Children.Add(content);
    }

    /// <summary>Shows a web page full screen (the internet panel's On Screen and Show Video).</summary>
    public async void ShowWeb(string url, Microsoft.Web.WebView2.Core.CoreWebView2Environment? environment)
    {
        ShowNothing();
        var w = Open();
        // On a second screen the normal (faster) WebView2 is fine; on the only screen the composition
        // variant lets a touch reach the window to go back.
        Microsoft.Web.WebView2.Wpf.IWebView2 view;
        FrameworkElement element;
        if (HasSecondScreen)
        {
            var v = new Microsoft.Web.WebView2.Wpf.WebView2();
            view = v;
            element = v;
        }
        else
        {
            var v = new Microsoft.Web.WebView2.Wpf.WebView2CompositionControl();
            view = v;
            element = v;
        }
        ((Grid)w.Content).Children.Add(element);
        try
        {
            await view.EnsureCoreWebView2Async(environment);
            view.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            view.CoreWebView2.Navigate(url);
        }
        catch (Exception ex)
        {
            GluonApp.WriteLogLine("Screen: the page could not be shown: " + ex.Message);
            ShowNothing();
        }
    }
}
