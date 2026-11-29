using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LcarsHome.Core.Settings;

/// <summary>
/// Reads and writes Settings.cfg in the original Gluon format: top-level <c>key = value;</c> lines,
/// nested blocks such as <c>colors { 0 = -16777216; ... }</c>, and // comments. Writing changes only
/// the lines of the settings that changed, so comments, blocks and unknown settings stay as they are.
/// </summary>
public static partial class SettingsCfg
{
    /// <summary>The top-level <c>key = value;</c> settings (keys ignore case; quotes are taken off).</summary>
    public static Dictionary<string, string> Parse(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int depth = 0;
        foreach (var raw in SplitLines(text))
        {
            var line = raw.Trim();
            if (depth == 0)
            {
                var m = Setting().Match(line);
                if (m.Success)
                    values[m.Groups[1].Value] = Unquote(m.Groups[2].Value);
            }
            depth = Math.Max(0, depth + Depth(line));
        }
        return values;
    }

    /// <summary>The colours of the <c>colors { N = argb; }</c> block (and <c>colors.N = argb;</c> lines).</summary>
    public static Dictionary<int, int> ParseColors(string text)
    {
        var colors = new Dictionary<int, int>();
        foreach (Match block in ColorBlock().Matches(text))
            foreach (Match m in ColorEntry().Matches(block.Groups[1].Value))
                colors[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)] = ParseArgb(m.Groups[2].Value);
        foreach (Match m in ColorSetting().Matches(text))
            colors[int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)] = ParseArgb(m.Groups[2].Value);
        return colors;
    }

    /// <summary>
    /// Writes changed settings into the text of a Settings.cfg. A value of null removes the setting,
    /// an empty string writes <c>key = "";</c> (to override another Settings.cfg). New settings are
    /// added at the end. When <paramref name="colors"/> is given, the colours block is replaced.
    /// </summary>
    public static string Update(string text, IReadOnlyDictionary<string, string?> values, IReadOnlyDictionary<int, int>? colors = null)
    {
        var nl = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = SplitLines(text).ToList();
        if (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);

        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var output = new List<string>();
        int depth = 0;
        bool colorsWritten = false;
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (depth == 0 && colors != null && IsColorsStart(lines, i, out int end))
            {
                // Replace the whole colours block (and colors.N lines go too, below)
                if (!colorsWritten)
                    output.AddRange(FormatColors(colors));
                colorsWritten = true;
                i = end;
                continue;
            }
            if (depth == 0)
            {
                var m = Setting().Match(line);
                if (m.Success)
                {
                    var key = m.Groups[1].Value;
                    if (colors != null && key.StartsWith("colors.", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (values.TryGetValue(key, out var v))
                    {
                        // Write the first occurrence, drop repeats
                        if (v != null && done.Add(key))
                            output.Add(Format(key, v));
                        else
                            done.Add(key);
                        continue;
                    }
                }
            }
            depth = Math.Max(0, depth + Depth(line));
            output.Add(lines[i]);
        }

        var added = values.Where(kv => kv.Value != null && !done.Contains(kv.Key)).ToList();
        if (added.Count > 0 && output.Count > 0 && output[^1].Trim().Length > 0)
            output.Add("");
        foreach (var kv in added)
            output.Add(Format(kv.Key, kv.Value!));
        if (colors != null && !colorsWritten)
        {
            if (output.Count > 0 && output[^1].Trim().Length > 0)
                output.Add("");
            output.AddRange(FormatColors(colors));
        }
        return string.Join(nl, output) + nl;
    }

    /// <summary>A setting line: numbers bare, everything else in quotes (as Gluon wrote them).</summary>
    public static string Format(string key, string value)
    {
        value = value.Replace("\r", "").Replace("\n", " ").Trim();
        bool number = value.Length > 0 && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
        return number ? $"{key} = {value};" : $"{key} = \"{value.Replace("\"", "'")}\";";
    }

    private static IEnumerable<string> FormatColors(IReadOnlyDictionary<int, int> colors)
    {
        yield return "colors";
        yield return "{";
        foreach (var kv in colors.OrderBy(c => c.Key))
            yield return $"\t{kv.Key} = {kv.Value.ToString(CultureInfo.InvariantCulture)};";
        yield return "}";
    }

    // "colors {" or "colors" with "{" on the next line, up to the matching "}"
    private static bool IsColorsStart(List<string> lines, int i, out int end)
    {
        end = i;
        var line = lines[i].Trim();
        if (!ColorsHeader().IsMatch(line))
            return false;
        int open = i;
        if (!line.Contains('{'))
        {
            open = i + 1;
            while (open < lines.Count && lines[open].Trim().Length == 0)
                open++;
            if (open >= lines.Count || !lines[open].Trim().StartsWith('{'))
                return false;
        }
        int depth = 0;
        for (int j = open; j < lines.Count; j++)
        {
            depth += Depth(lines[j].Trim());
            if (depth <= 0)
            {
                end = j;
                return true;
            }
        }
        end = lines.Count - 1;
        return true;
    }

    private static int Depth(string line)
    {
        // Braces inside quoted values (map.url = "...{zoom}...") don't count
        int d = 0;
        bool quoted = false;
        foreach (var ch in line)
        {
            if (ch == '"') quoted = !quoted;
            else if (!quoted && ch == '{') d++;
            else if (!quoted && ch == '}') d--;
        }
        return d;
    }

    private static string Unquote(string value)
    {
        value = value.Trim();
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
            return value[1..^1];
        return value.Trim('"');
    }

    private static int ParseArgb(string value) => unchecked((int)long.Parse(value, CultureInfo.InvariantCulture));

    private static IEnumerable<string> SplitLines(string text) => text.Replace("\r\n", "\n").Split('\n');

    [GeneratedRegex(@"^([A-Za-z][\w.]*)\s*=\s*(.*?)\s*;\s*$")]
    private static partial Regex Setting();

    [GeneratedRegex(@"^colors\s*(\{.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex ColorsHeader();

    [GeneratedRegex(@"\bcolors\s*\{([^}]*)\}")]
    private static partial Regex ColorBlock();

    [GeneratedRegex(@"(\d+)\s*=\s*(-?\d+)\s*;")]
    private static partial Regex ColorEntry();

    [GeneratedRegex(@"colors\.(\d+)\s*=\s*(-?\d+)\s*;")]
    private static partial Regex ColorSetting();
}
