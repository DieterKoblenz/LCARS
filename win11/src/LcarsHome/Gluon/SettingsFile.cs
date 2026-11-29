using System.IO;
using LcarsHome.Core.Settings;

namespace LcarsHome.Gluon;

/// <summary>Reads top-level <c>key = value;</c> settings from Settings.cfg files (colours are read by ColorPalette).</summary>
internal static class SettingsFile
{
    public static Dictionary<string, string> LoadValues(IEnumerable<string> files)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!File.Exists(file))
                continue;
            foreach (var (k, v) in SettingsCfg.Parse(File.ReadAllText(file)))
                values[k] = v.Trim();
        }
        return values;
    }
}
