using LcarsHome.Core.Radar;

namespace LcarsHome.Core.Tests;

public sealed class RadarTests
{
    private const uint Map = 0xFF336633;
    private const uint Rain = 0xFF0000FF;

    // A 10x10 loop where the home pixel (5,5) has rain in the given frames.
    private static (List<uint[]> Frames, List<uint[]> Masks) Loop(int count, params int[] rainFrames)
    {
        var frames = new List<uint[]>();
        var masks = new List<uint[]>();
        for (int i = 0; i < count; i++)
        {
            var f = Enumerable.Repeat(Map, 100).ToArray();
            var m = new uint[100];
            if (rainFrames.Contains(i))
            {
                f[55] = Rain;
                m[55] = Rain;
            }
            frames.Add(f);
            masks.Add(m);
        }
        return (frames, masks);
    }

    [Fact]
    public void FindsIncomingAndClearFrames()
    {
        var (frames, masks) = Loop(10, 2, 3);
        var r = RadarProcessor.Process(frames, 10, 10, masks, 5, 5, 0);
        Assert.Equal(2, r.IncomingFrame);
        Assert.Equal(4, r.ClearFrame);
        Assert.Equal(10, r.Frames.Length);
    }

    [Fact]
    public void NoRainMeansNoIncoming()
    {
        var (frames, masks) = Loop(6);
        var r = RadarProcessor.Process(frames, 10, 10, masks, 5, 5);
        Assert.Null(r.IncomingFrame);
    }

    [Fact]
    public void WithoutMasksComparesWithFirstFrame()
    {
        var (frames, _) = Loop(8, 3);
        var r = RadarProcessor.Process(frames, 10, 10, null, 5, 5, 0);
        Assert.Equal(3, r.IncomingFrame);
        Assert.Equal(4, r.ClearFrame);
    }

    [Fact]
    public void RecoloursDryGreyAndRainBlue()
    {
        var (frames, masks) = Loop(1, 0);
        var r = RadarProcessor.Process(frames, 10, 10, masks, 5, 5);
        uint dry = r.Frames[0][0], rain = r.Frames[0][55];
        // Dry pixels are nearly grey
        int dr = (int)(dry >> 16 & 0xFF), dg = (int)(dry >> 8 & 0xFF), db = (int)(dry & 0xFF);
        Assert.True(Math.Abs(dr - dg) < 12 && Math.Abs(dg - db) < 12);
        // Rain keeps its blue (tinted and brightened)
        Assert.Equal(0xFFu, rain & 0xFF);
        Assert.Equal(0xFFu, rain >> 24);
    }
}
