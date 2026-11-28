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
/// small API the panels use (URL, Ctlcontrols, currentMedia, settings, playState), on WPF's
/// MediaElement. Shows .srt subtitles next to the file, which the original did through a plugin.
/// </summary>
public sealed class MediaHost : Canvas, IVisibleInfo
{
    private readonly MediaElement media = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, Stretch = Stretch.Uniform };
    private readonly TextBlock subtitle = new()
    {
        Foreground = Brushes.White, FontFamily = new FontFamily("Arial"), FontSize = 26, TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.Wrap, Effect = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 2, BlurRadius = 3 },
    };
    private readonly GTimer subtitletimer = new(200);
    private List<(TimeSpan from, TimeSpan to, string text)> subtitles = new();
    private double? pendingPosition;
    private string url = "";

    public MediaHost()
    {
        Background = Brushes.Black;
        ClipToBounds = true;
        Children.Add(media);
        Children.Add(subtitle);
        Ctlcontrols = new ControlsApi(this);
        currentMedia = new MediaApi(this);
        settings = new SettingsApi(this);
        media.MediaOpened += (_, _) =>
        {
            if (pendingPosition is double p)
                media.Position = TimeSpan.FromSeconds(p);
            pendingPosition = null;
            if (playState == WMPPlayState.wmppsTransitioning)
                SetState(WMPPlayState.wmppsPlaying);
        };
        media.MediaEnded += (_, _) =>
        {
            if (--playsLeft > 0)
            {
                media.Position = TimeSpan.Zero;
                media.Play();
                return;
            }
            SetState(WMPPlayState.wmppsMediaEnded);
            SetState(WMPPlayState.wmppsStopped);
        };
        media.MediaFailed += (_, e) =>
        {
            GluonApp.WriteLogLine($"Media player could not play {url}: {e.ErrorException?.Message}");
            SetState(WMPPlayState.wmppsStopped);
        };
        SizeChanged += (_, _) => Layout();
        subtitletimer.Tick += (_, _) => UpdateSubtitle();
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
    public bool stretchToFit { get => media.Stretch != Stretch.None; set => media.Stretch = value ? Stretch.Uniform : Stretch.None; }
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
            media.Source = new Uri(Path.GetFullPath(url));
            SetState(WMPPlayState.wmppsTransitioning);
            media.Play();
        }
    }

    public void close()
    {
        media.Stop();
        media.Close();
        media.Source = null;
        subtitles.Clear();
        subtitle.Text = "";
        subtitletimer.Stop();
        playState = WMPPlayState.wmppsUndefined;
    }

    private void SetState(WMPPlayState s)
    {
        playState = s;
        PlayStateChange?.Invoke(this, new PlayStateChangeEventArgs((int)s));
    }

    private void Layout()
    {
        media.Width = ActualWidth;
        media.Height = ActualHeight;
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
        var pos = media.Position;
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
            h.media.Play();
            h.SetState(h.media.NaturalDuration.HasTimeSpan || h.media.Source == null ? WMPPlayState.wmppsPlaying : WMPPlayState.wmppsTransitioning);
        }

        public void pause()
        {
            h.media.Pause();
            h.SetState(WMPPlayState.wmppsPaused);
        }

        public void stop()
        {
            h.media.Stop();
            h.SetState(WMPPlayState.wmppsStopped);
        }

        public double currentPosition
        {
            get => h.pendingPosition ?? h.media.Position.TotalSeconds;
            set
            {
                if (h.media.NaturalDuration.HasTimeSpan)
                    h.media.Position = TimeSpan.FromSeconds(value);
                else
                    h.pendingPosition = value;
            }
        }
    }

    public sealed class MediaApi(MediaHost h)
    {
        public double duration => h.media.NaturalDuration.HasTimeSpan ? h.media.NaturalDuration.TimeSpan.TotalSeconds : 0;
    }

    public sealed class SettingsApi(MediaHost h)
    {
        public int volume
        {
            get => (int)Math.Round(h.media.Volume * 100);
            set => h.media.Volume = Math.Clamp(value, 0, 100) / 100.0;
        }

        public bool enableErrorDialogs { get; set; }
        public int playCount { get; set; } = 1;
    }
}
