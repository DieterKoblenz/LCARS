using System.IO;
using System.Media;

namespace LcarsHome.Services;

/// <summary>Plays the original LCARS sound effects (Sounds\*.wav next to the executable).</summary>
public sealed class SoundService : IDisposable
{
    public const string Click = "207";
    public const string Confirm = "214";
    public const string Alarm = "alarm";
    public const string Error = "error";
    public const string Granted = "accessgranted";

    private readonly Dictionary<string, SoundPlayer> players = new(StringComparer.OrdinalIgnoreCase);
    private SoundPlayer? looping;

    public bool Enabled { get; set; } = true;

    public SoundService()
    {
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

    public void Play(string name)
    {
        if (Enabled && players.TryGetValue(name, out var p))
            p.Play();
    }

    public void PlayLoop(string name)
    {
        if (!Enabled || !players.TryGetValue(name, out var p))
            return;
        StopLoop();
        looping = p;
        p.PlayLooping();
    }

    public void StopLoop()
    {
        looping?.Stop();
        looping = null;
    }

    public void Dispose()
    {
        StopLoop();
        foreach (var p in players.Values)
            p.Dispose();
    }
}
