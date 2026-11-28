namespace LcarsHome.Core.Radar;

/// <summary>Result of processing a radar loop: recoloured frames and when rain arrives or clears.</summary>
public sealed record RadarResult(uint[][] Frames, int? IncomingFrame, int? ClearFrame);

/// <summary>
/// The image processing of the original Buienradar panel. Pixels without rain are desaturated
/// and brightened a little; rain is tinted blue and brightened. Rain at the home location sets
/// the "incoming" frame, and three dry frames in a row after it set the "clear" frame.
/// Pixels are 32-bit BGRA (0xAARRGGBB).
/// </summary>
public static class RadarProcessor
{
    public const int ClearFrames = 3;

    /// <param name="frames">Composed animation frames, all width × height.</param>
    /// <param name="rainMasks">
    /// Optional frames of the same loop without the map, where a transparent pixel means no rain.
    /// Without them, a pixel counts as dry when it equals the first frame, as in the original
    /// (whose first frame was the bare map).
    /// </param>
    public static RadarResult Process(IReadOnlyList<uint[]> frames, int width, int height,
        IReadOnlyList<uint[]>? rainMasks, int locationX, int locationY, int locationRadius = 2)
    {
        bool useMasks = rainMasks != null && rainMasks.Count == frames.Count &&
                        rainMasks.All(m => m.Length == width * height);
        var first = frames.Count > 0 ? frames[0] : Array.Empty<uint>();
        var result = new uint[frames.Count][];
        int? incoming = null, clear = null;
        bool isIncoming = false;
        int clearFrameCount = 0;

        for (int i = 0; i < frames.Count; i++)
        {
            var src = frames[i];
            var dst = new uint[src.Length];
            bool wholeFrameClear = true;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int p = y * width + x;
                    bool isClear = useMasks
                        ? (rainMasks![i][p] >> 24) == 0
                        : (src[p] & 0xFFFFFF) == (first[p] & 0xFFFFFF);

                    bool atLocation = Math.Abs(x - locationX) <= locationRadius && Math.Abs(y - locationY) <= locationRadius;
                    if (!isClear && atLocation && (useMasks || i > 0))
                    {
                        wholeFrameClear = false;
                        if (!isIncoming)
                        {
                            incoming = i;
                            isIncoming = true;
                            clearFrameCount = 0;
                        }
                        if (clearFrameCount < ClearFrames)
                            clearFrameCount = 0;
                    }

                    dst[p] = isClear ? DryPixel(src[p]) : RainPixel(src[p]);
                }
            }

            if (wholeFrameClear)
            {
                clearFrameCount++;
                if (clearFrameCount == ClearFrames)
                    clear = i - (ClearFrames - 1);
            }
            result[i] = dst;
        }

        return new RadarResult(result, incoming, clearFrameCount >= ClearFrames ? clear : null);
    }

    // Desaturate, keep 10% colour, scale by 1.1 and add 10 (PixelColor maths of the original).
    internal static uint DryPixel(uint c)
    {
        float a = A(c), r = R(c), g = G(c), b = B(c);
        float l = r * 0.3f + g * 0.59f + b * 0.11f;
        l = Byte(l) / 255f;
        r = Byte(l * 0.9f + r * 0.1f) / 255f;
        g = Byte(l * 0.9f + g * 0.1f) / 255f;
        b = Byte(l * 0.9f + b * 0.1f) / 255f;
        r = Byte(Math.Clamp(r * 1.1f, 0, 1)) / 255f;
        g = Byte(Math.Clamp(g * 1.1f, 0, 1)) / 255f;
        b = Byte(Math.Clamp(b * 1.1f, 0, 1)) / 255f;
        const float add = 10 / 255f;
        return Pack(a, Math.Clamp(r + add, 0, 1), Math.Clamp(g + add, 0, 1), Math.Clamp(b + add, 0, 1));
    }

    // Modulate with (160,160,250) and scale by 1.8.
    internal static uint RainPixel(uint c)
    {
        float a = A(c);
        float r = Byte(R(c) * (160 / 255f)) / 255f;
        float g = Byte(G(c) * (160 / 255f)) / 255f;
        float b = Byte(B(c) * (250 / 255f)) / 255f;
        return Pack(a, Math.Clamp(r * 1.8f, 0, 1), Math.Clamp(g * 1.8f, 0, 1), Math.Clamp(b * 1.8f, 0, 1));
    }

    private static float A(uint c) => ((c >> 24) & 0xFF) / 255f;
    private static float R(uint c) => ((c >> 16) & 0xFF) / 255f;
    private static float G(uint c) => ((c >> 8) & 0xFF) / 255f;
    private static float B(uint c) => (c & 0xFF) / 255f;
    private static byte Byte(float v) => (byte)(v * 255f);

    private static uint Pack(float a, float r, float g, float b) =>
        ((uint)Byte(a) << 24) | ((uint)Byte(r) << 16) | ((uint)Byte(g) << 8) | Byte(b);
}
