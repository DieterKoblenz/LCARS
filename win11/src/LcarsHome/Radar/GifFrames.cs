using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LcarsHome.Radar;

/// <summary>Decodes an animated GIF into fully composed BGRA frames (GIF frames can be partial updates).</summary>
public static class GifFrames
{
    public static (List<uint[]> Frames, int Width, int Height) Decode(byte[] data)
    {
        var decoder = new GifBitmapDecoder(new MemoryStream(data), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        int width = decoder.Frames[0].PixelWidth, height = decoder.Frames[0].PixelHeight;
        if (decoder.Metadata is BitmapMetadata meta)
        {
            width = Read(meta, "/logscrdesc/Width", width);
            height = Read(meta, "/logscrdesc/Height", height);
        }

        var canvas = new uint[width * height];
        var frames = new List<uint[]>();
        foreach (var frame in decoder.Frames)
        {
            var fm = frame.Metadata as BitmapMetadata;
            int left = fm != null ? Read(fm, "/imgdesc/Left", 0) : 0;
            int top = fm != null ? Read(fm, "/imgdesc/Top", 0) : 0;
            int disposal = fm != null ? Read(fm, "/grctlext/Disposal", 0) : 0;

            var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            int fw = bgra.PixelWidth, fh = bgra.PixelHeight;
            var pixels = new uint[fw * fh];
            bgra.CopyPixels(pixels, fw * 4, 0);

            var before = disposal == 3 ? (uint[])canvas.Clone() : null;
            for (int y = 0; y < fh; y++)
            {
                int cy = y + top;
                if (cy < 0 || cy >= height) continue;
                for (int x = 0; x < fw; x++)
                {
                    int cx = x + left;
                    if (cx < 0 || cx >= width) continue;
                    uint p = pixels[y * fw + x];
                    if ((p >> 24) != 0)
                        canvas[cy * width + cx] = p;
                }
            }
            frames.Add((uint[])canvas.Clone());

            if (disposal == 2)
            {
                for (int y = Math.Max(0, top); y < Math.Min(height, top + fh); y++)
                    for (int x = Math.Max(0, left); x < Math.Min(width, left + fw); x++)
                        canvas[y * width + x] = 0;
            }
            else if (before != null)
            {
                canvas = before;
            }
        }
        return (frames, width, height);
    }

    public static BitmapSource ToBitmap(uint[] pixels, int width, int height)
    {
        var bmp = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bmp.Freeze();
        return bmp;
    }

    private static int Read(BitmapMetadata m, string query, int fallback)
    {
        try
        {
            return m.GetQuery(query) switch
            {
                ushort u => u,
                byte b => b,
                int i => i,
                _ => fallback,
            };
        }
        catch (Exception)
        {
            return fallback;
        }
    }
}
