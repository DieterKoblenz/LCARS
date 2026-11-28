using System.IO;
using System.Text.RegularExpressions;

namespace LcarsHome.Gluon;

/// <summary>Reads top-level <c>key = value;</c> settings from Settings.cfg files (colours are read by ColorPalette).</summary>
internal static partial class SettingsFile
{
    public static Dictionary<string, string> LoadValues(IEnumerable<string> files)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!File.Exists(file))
                continue;
            int depth = 0;
            foreach (var raw in File.ReadAllLines(file))
            {
                var line = raw.Trim();
                if (depth == 0)
                {
                    var m = Setting().Match(line);
                    if (m.Success)
                        values[m.Groups[1].Value] = m.Groups[2].Value.Trim().Trim('"');
                }
                depth += line.Count(ch => ch == '{') - line.Count(ch => ch == '}');
                depth = Math.Max(0, depth);
            }
        }
        return values;
    }

    [GeneratedRegex(@"^([A-Za-z][\w.]*)\s*=\s*(.*?)\s*;\s*$")]
    private static partial Regex Setting();
}
