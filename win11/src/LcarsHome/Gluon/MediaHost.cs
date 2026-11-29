using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LcarsHome.Gluon;

/// <summary>Windows Media Player's play states, as the original panel code compares them.</summary>
public enum WMPPlayState
{
    wmppsUndefined = 0,
    wmppsStopped = 1,
    wmppsPaused = 2,
    wmppsPlaying = 3,
    wmppsMediaEnded = 8,
    wmppsTransitioning = 9,
    wmppsReady = 10,
}

public sealed class PlayStateChangeEventArgs(int newState) : EventArgs
{
    public int newState { get; } = newState;
}

/// <summary>
/// Stands in for the original's embedded Windows Media Player (AxWindowsMediaPlayer): the same
/// small API the panels use (URL, Ctlcontrols, currentMedia, settings, playState), on the Windows
/// media player (Windows.Media.Playback), which plays what Windows has codecs for, WebM included
/// (WPF's MediaElement can't open WebM). Shows .srt subtitles next to the file, which the original
/// did through a plugin.
/// </summary>
public sealed class MediaHost : Canvas, IVisibleInfo, IDisposable
{
    private readonly Image video = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock subtitle = new()
    {
        Foreground = Brushes.White, FontFamily = new FontFamily("Arial"), FontSize = 26, TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.Wrap, Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 2, BlurRadius = 3 },
    };
    private readonly GTimer subtitletimer = new(200);
    private List<(TimeSpan from, TimeSpan to, string text)> subtitles = new();
    private Windows.Media.Playback.MediaPlayer? mediaPlayer;
    private VideoFrameCopier? frames;
    private bool opened, unavailable;
    private double? pendingPosition;
    private double volume = 1;
    private int generation;
    private string url = "";

    public MediaHost()
    {
        Background = Brushes.Black;
        ClipToBounds = true;
        Children.Add(video);
        Children.Add(subtitle);
        Ctlcontrols = new ControlsApi(this);
        currentMedia = new MediaApi(this);
        settings = new SettingsApi(this);
        SizeChanged += (_, _) => Layout();
        subtitletimer.Tick += (_, _) => UpdateSubtitle();
    }

    /// <summary>True when the last file could not be played.</summary>
    public bool Failed { get; private set; }

    /// <summary>The Windows media player, made the first time something plays.</summary>
    private Windows.Media.Playback.MediaPlayer? Player
    {
        get
        {
            if (mediaPlayer != null || unavailable)
                return mediaPlayer;
            try
            {
                var p = new Windows.Media.Playback.MediaPlayer
                {
                    AutoPlay = false,
                    IsVideoFrameServerEnabled = true,
                    Volume = volume,
                };
                p.CommandManager.IsEnabled = false; // not on the media keys / Windows media overlay
                frames = new VideoFrameCopier(Dispatcher, img => video.Source = img);
                p.VideoFrameAvailable += (s, _) => frames?.FrameAvailable(s);
                // The player's events come on other threads; each carries the file it was for.
                p.MediaOpened += (_, _) => { var g = generation; Dispatcher.BeginInvoke(() => OnOpened(g)); };
                p.MediaEnded += (_, _) => { var g = generation; Dispatcher.BeginInvoke(() => OnEnded(g)); };
                p.MediaFailed += (_, e) =>
                {
                    var g = generation;
                    var msg = e.ErrorMessage is { Length: > 0 } m ? m : e.Error.ToString();
                    Dispatcher.BeginInvoke(() => OnFailed(g, msg));
                };
                mediaPlayer = p;
            }
            catch (Exception e)
            {
                unavailable = true;
                GluonApp.WriteLogLine("The Windows media player is not available: " + e.Message);
            }
            return mediaPlayer;
        }
    }

    private void OnOpened(int g)
    {
        if (g != generation || mediaPlayer == null)
            return;
        opened = true;
        if (pendingPosition is double p)
            mediaPlayer.PlaybackSession.Position = TimeSpan.FromSeconds(p);
        pendingPosition = null;
        if (playState == WMPPlayState.wmppsTransitioning)
            SetState(WMPPlayState.wmppsPlaying);
    }

    private void OnEnded(int g)
    {
        if (g != generation || mediaPlayer == null)
            return;
        if (--playsLeft > 0)
        {
            mediaPlayer.PlaybackSession.Position = TimeSpan.Zero;
            mediaPlayer.Play();
            return;
        }
        SetState(WMPPlayState.wmppsMediaEnded);
        SetState(WMPPlayState.wmppsStopped);
    }

    private void OnFailed(int g, string message)
    {
        if (g != generation)
            return;
        GluonApp.WriteLogLine($"Media player could not play {url}: {message}");
        Failed = true;
        SetState(WMPPlayState.wmppsStopped);
    }

    public int TabIndex { get; set; }
    public string? Anchor { get; set; }
    public bool Visible
    {
        get => Visibility == Visibility.Visible;
        set => Visibility = value ? Visibility.Visible : Visibility.Hidden;
    }
    public bool GetCoreVisible() => Visible;

    public int Left { get => (int)GetLeft(this); set => SetLeft(this, value); }
    public int Top { get => (int)GetTop(this); set => SetTop(this, value); }

    // Properties the original set once; kept so the ported code reads the same.
    public string uiMode { get; set; } = "none";
    public bool stretchToFit { get => video.Stretch != Stretch.None; set => video.Stretch = value ? Stretch.Uniform : Stretch.None; }
    public bool Ctlenabled { get; set; }
    public bool enableContextMenu { get; set; }
    public bool windowlessVideo { get; set; }

    public WMPPlayState playState { get; private set; } = WMPPlayState.wmppsUndefined;
    public event EventHandler<PlayStateChangeEventArgs>? PlayStateChange;

    public ControlsApi Ctlcontrols { get; }
    public MediaApi currentMedia { get; }
    public SettingsApi settings { get; }

    private int playsLeft = 1;

    /// <summary>Setting the URL starts playing it, as Windows Media Player's autoStart did.</summary>
    public string URL
    {
        get => url;
        set
        {
            url = value ?? "";
            playsLeft = Math.Max(1, settings.playCount);
            LoadSubtitles(url);
            if (url.Length == 0)
            {
                close();
                return;
            }
            generation++;
            opened = false;
            Failed = false;
            frames?.Clear();
            var p = Player;
            if (p == null)
            {
                Failed = true;
                SetState(WMPPlayState.wmppsStopped);
                return;
            }
            p.Source = Windows.Media.Core.MediaSource.CreateFromUri(new Uri(Path.GetFullPath(url)));
            SetState(WMPPlayState.wmppsTransitioning);
            p.Play();
        }
    }

    public void close()
    {
        generation++;
        opened = false;
        pendingPosition = null;
        if (mediaPlayer != null)
        {
            mediaPlayer.Pause();
            mediaPlayer.Source = null;
        }
        frames?.Clear();
        subtitles.Clear();
        subtitle.Text = "";
        subtitletimer.Stop();
        playState = WMPPlayState.wmppsUndefined;
    }

    public void Dispose()
    {
        close();
        mediaPlayer?.Dispose();
        mediaPlayer = null;
        frames?.Dispose();
        frames = null;
    }

    private TimeSpan Position => mediaPlayer?.PlaybackSession.Position ?? TimeSpan.Zero;

    private void SetState(WMPPlayState s)
    {
        playState = s;
        PlayStateChange?.Invoke(this, new PlayStateChangeEventArgs((int)s));
    }

    private void Layout()
    {
        video.Width = ActualWidth;
        video.Height = ActualHeight;
        subtitle.Width = ActualWidth * 0.9;
        SetLeft(subtitle, ActualWidth * 0.05);
        subtitle.FontSize = Math.Max(14, ActualHeight / 18);
        subtitle.Measure(new Size(subtitle.Width, double.PositiveInfinity));
        SetTop(subtitle, ActualHeight - subtitle.DesiredSize.Height - ActualHeight * 0.04);
    }

    // ---- subtitles ---------------------------------------------------------

    private static readonly Regex SrtTime = new(@"(\d+):(\d+):(\d+)[,.](\d+)\s*-->\s*(\d+):(\d+):(\d+)[,.](\d+)");

    private void LoadSubtitles(string file)
    {
        subtitles = new();
        subtitle.Text = "";
        try
        {
            var srt = Path.ChangeExtension(file, ".srt");
            if (file.Length > 0 && File.Exists(srt))
                subtitles = ParseSrt(File.ReadAllText(srt));
        }
        catch (IOException e)
        {
            GluonApp.WriteLogLine(e.GetType().Name + " while reading subtitles: " + e.Message);
        }
        if (subtitles.Count > 0)
            subtitletimer.Start();
        else
            subtitletimer.Stop();
    }

    public static List<(TimeSpan, TimeSpan, string)> ParseSrt(string text)
    {
        var list = new List<(TimeSpan, TimeSpan, string)>();
        foreach (var block in Regex.Split(text.Replace("\r\n", "\n"), @"\n\s*\n"))
        {
            var m = SrtTime.Match(block);
            if (!m.Success)
                continue;
            TimeSpan T(int i) => new(0, int.Parse(m.Groups[i].Value), int.Parse(m.Groups[i + 1].Value), int.Parse(m.Groups[i + 2].Value), int.Parse(m.Groups[i + 3].Value.PadRight(3, '0')[..3]));
            var lines = block[(m.Index + m.Length)..].Trim('\n', ' ');
            list.Add((T(1), T(5), Regex.Replace(lines, "<[^>]+>", "")));
        }
        return list;
    }

    private void UpdateSubtitle()
    {
        var pos = Position;
        var s = subtitles.FirstOrDefault(x => pos >= x.from && pos <= x.to).text ?? "";
        if (s != subtitle.Text)
        {
            subtitle.Text = s;
            Layout();
        }
    }

    // ---- WMP-like sub objects ---------------------------------------------

    public sealed class ControlsApi(MediaHost h)
    {
        public void play()
        {
            // A file that failed stays stopped (the panel already moved on)
            if (h.Failed || h.mediaPlayer == null)
                return;
            h.mediaPlayer.Play();
            h.SetState(h.opened || h.mediaPlayer.Source == null ? WMPPlayState.wmppsPlaying : WMPPlayState.wmppsTransitioning);
        }

        public void pause()
        {
            h.mediaPlayer?.Pause();
            h.SetState(WMPPlayState.wmppsPaused);
        }

        public void stop()
        {
            if (h.mediaPlayer != null)
            {
                h.mediaPlayer.Pause();
                if (h.opened)
                    h.mediaPlayer.PlaybackSession.Position = TimeSpan.Zero;
            }
            h.SetState(WMPPlayState.wmppsStopped);
        }

        public double currentPosition
        {
            get => h.pendingPosition ?? h.Position.TotalSeconds;
            set
            {
                if (h.opened && h.mediaPlayer != null)
                    h.mediaPlayer.PlaybackSession.Position = TimeSpan.FromSeconds(value);
                else
                    h.pendingPosition = value;
            }
        }
    }

    public sealed class MediaApi(MediaHost h)
    {
        public double duration => h.opened && h.mediaPlayer != null ? h.mediaPlayer.PlaybackSession.NaturalDuration.TotalSeconds : 0;
    }

    public sealed class SettingsApi(MediaHost h)
    {
        public int volume
        {
            get => (int)Math.Round(h.volume * 100);
            set
            {
                h.volume = Math.Clamp(value, 0, 100) / 100.0;
                if (h.mediaPlayer != null)
                    h.mediaPlayer.Volume = h.volume;
            }
        }

        public bool enableErrorDialogs { get; set; }
        public int playCount { get; set; } = 1;
    }
}
