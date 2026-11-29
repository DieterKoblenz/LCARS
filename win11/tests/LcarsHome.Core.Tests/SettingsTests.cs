using LcarsHome.Core.Settings;

namespace LcarsHome.Core.Tests;

public class SettingsTests
{
    private const string Original = "// my settings\r\ncolors\r\n{\r\n\t0 = -16777216;\r\n\t1 = -32768;\r\n}\r\n\r\nlibraryroot\r\n{\r\nC:/Media\r\n}\r\nns.key = \"abc\";\r\nns.walk = 10;\r\nmap.url = \"https://osm.org/#map={zoom}/{lat}/{lon}\";\r\nremote.port = 8666;\r\n";

    [Fact]
    public void ParsesTopLevelSettingsOnly()
    {
        var v = SettingsCfg.Parse(Original);
        Assert.Equal("abc", v["ns.key"]);
        Assert.Equal("10", v["NS.WALK"]);
        Assert.Equal("https://osm.org/#map={zoom}/{lat}/{lon}", v["map.url"]);
        Assert.Equal("8666", v["remote.port"]);
        Assert.False(v.ContainsKey("0"));
    }

    [Fact]
    public void ParsesColours()
    {
        var c = SettingsCfg.ParseColors(Original);
        Assert.Equal(-16777216, c[0]);
        Assert.Equal(-32768, c[1]);
    }

    [Fact]
    public void UpdateChangesOnlyWhatChanged()
    {
        var text = SettingsCfg.Update(Original, new Dictionary<string, string?>
        {
            ["ns.key"] = "new key",
            ["ns.station"] = "STD",
            ["remote.port"] = null,
            ["buienradar.name"] = "",
        });
        Assert.Contains("// my settings\r\n", text);
        Assert.Contains("ns.key = \"new key\";", text);
        Assert.Contains("ns.walk = 10;", text);
        Assert.Contains("ns.station = \"STD\";", text);
        Assert.Contains("buienradar.name = \"\";", text);
        Assert.DoesNotContain("remote.port", text);
        Assert.Contains("libraryroot\r\n{\r\nC:/Media\r\n}", text);
        Assert.Contains("\t1 = -32768;", text);

        var v = SettingsCfg.Parse(text);
        Assert.Equal("new key", v["ns.key"]);
        Assert.Equal("STD", v["ns.station"]);
        Assert.Equal("", v["buienradar.name"]);
        Assert.Equal("https://osm.org/#map={zoom}/{lat}/{lon}", v["map.url"]);
    }

    [Fact]
    public void UpdateReplacesColours()
    {
        var text = SettingsCfg.Update(Original, new Dictionary<string, string?>(), new Dictionary<int, int> { [0] = -1, [2] = -65536 });
        var c = SettingsCfg.ParseColors(text);
        Assert.Equal(2, c.Count);
        Assert.Equal(-1, c[0]);
        Assert.Equal(-65536, c[2]);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "colors"));
        Assert.Equal("abc", SettingsCfg.Parse(text)["ns.key"]);
    }

    [Fact]
    public void UpdateOfEmptyFile()
    {
        var text = SettingsCfg.Update("", new Dictionary<string, string?> { ["buienradar.lat"] = "51.0", ["libraryroot"] = @"D:\Media" },
            new Dictionary<int, int> { [0] = -16777216 });
        var v = SettingsCfg.Parse(text);
        Assert.Equal("51.0", v["buienradar.lat"]);
        Assert.Equal(@"D:\Media", v["libraryroot"]);
        Assert.Equal(-16777216, SettingsCfg.ParseColors(text)[0]);
    }
}
