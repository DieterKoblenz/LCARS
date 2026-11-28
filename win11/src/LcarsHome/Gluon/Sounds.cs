using System.IO;
using System.Media;

namespace LcarsHome.Gluon;

/// <summary>The original SoundsManager: every Sounds\*.wav by name, with Play, PlayLoop and Stop.</summary>
public sealed class Sounds : IDisposable
{
    private readonly Dictionary<string, SoundPlayer> players = new(StringComparer.OrdinalIgnoreCase);
    private string? looping;

    public bool Enabled { get; set; } = true;

    /// <summary>A silent instance used before the app has started.</summary>
    public static readonly Sounds None = new(load: false);

    public Sounds() : this(load: true)
    {
    }

    private Sounds(bool load)
    {
        if (!load)
            return;
        var dir = Path.Combine(AppContext.BaseDirectory, "Sounds");
        if (!Directory.Exists(dir))
            return;
        foreach (var file in Directory.EnumerateFiles(dir, "*.wav"))
        {
            try
            {
                var p = new SoundPlayer(file);
                p.Load();
                players[Path.GetFileNameWithoutExtension(file)] = p;
            }
            catch (Exception)
            {
                // A broken sound file shouldn't stop the app.
            }
        }
    }

    public void Play(string? title)
    {
        if (!Enabled || string.IsNullOrEmpty(title) || !players.TryGetValue(title, out var p))
            return;
        looping = null;
        p.Play();
    }

    public void PlayLoop(string title)
    {
        if (!Enabled || !players.TryGetValue(title, out var p))
            return;
        looping = title;
        p.PlayLooping();
    }

    public void Stop(string title)
    {
        if (players.TryGetValue(title, out var p) && string.Equals(looping, title, StringComparison.OrdinalIgnoreCase))
        {
            p.Stop();
            looping = null;
        }
    }

    public void Dispose()
    {
        foreach (var p in players.Values)
            p.Dispose();
    }
}
