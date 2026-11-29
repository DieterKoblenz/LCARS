using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;
using WinMediaPlayer = Windows.Media.Playback.MediaPlayer;

namespace LcarsHome.Gluon;

/// <summary>
/// Gets the video of a WinRT MediaPlayer (in frame server mode) into a WPF bitmap: each frame is
/// copied to a Direct3D texture, read back and written into a WriteableBitmap on the UI thread.
/// WPF's own MediaElement can't open WebM; the WinRT player uses the codecs Windows has installed.
/// </summary>
internal sealed class VideoFrameCopier : IDisposable
{
    [DllImport("d3d11.dll", ExactSpelling = true)]
    private static extern int CreateDirect3D11SurfaceFromDXGISurface(IntPtr dxgiSurface, out IntPtr graphicsSurface);

    private readonly object sync = new();
    private readonly Dispatcher dispatcher;
    private readonly Action<ImageSource?> show;
    private ID3D11Device? device;
    private ID3D11DeviceContext? context;
    private ID3D11Texture2D? target, staging;
    private IDirect3DSurface? surface;
    private int width, height;
    private byte[] pixels = [];
    private bool framePending, failed, disposed;
    private int epoch; // goes up on Clear, so a frame of the previous file is not shown after it
    private WriteableBitmap? bitmap;

    public VideoFrameCopier(Dispatcher dispatcher, Action<ImageSource?> show)
    {
        this.dispatcher = dispatcher;
        this.show = show;
    }

    /// <summary>Called by the player (on a worker thread) when a new frame can be copied.</summary>
    public void FrameAvailable(WinMediaPlayer player)
    {
        int w = (int)player.PlaybackSession.NaturalVideoWidth, h = (int)player.PlaybackSession.NaturalVideoHeight;
        if (w <= 0 || h <= 0)
            return;
        int frameEpoch;
        lock (sync)
        {
            if (disposed || failed || framePending)
                return; // the UI hasn't shown the previous frame yet: skip this one
            try
            {
                EnsureTextures(w, h);
                player.CopyFrameToVideoSurface(surface);
                context!.CopyResource(staging!, target!);
                var map = context.Map(staging!, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
                try
                {
                    int stride = w * 4;
                    unsafe
                    {
                        fixed (byte* dst = pixels)
                            for (int y = 0; y < h; y++)
                                Buffer.MemoryCopy((byte*)map.DataPointer + (long)y * map.RowPitch, dst + (long)y * stride, stride, stride);
                    }
                }
                finally
                {
                    context.Unmap(staging!, 0);
                }
                framePending = true;
                frameEpoch = epoch;
            }
            catch (Exception e)
            {
                // No video then, but the sound keeps playing
                failed = true;
                GluonApp.WriteLogLine("Media player could not show the video: " + e.Message);
                return;
            }
        }
        dispatcher.BeginInvoke(DispatcherPriority.Render, () => ShowFrame(frameEpoch));
    }

    private void ShowFrame(int e)
    {
        lock (sync)
        {
            if (e != epoch)
                return; // framePending was reset by Clear
            framePending = false;
            if (disposed || width == 0)
                return;
            if (bitmap == null || bitmap.PixelWidth != width || bitmap.PixelHeight != height)
            {
                bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
                show(bitmap);
            }
            bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        }
    }

    private void EnsureTextures(int w, int h)
    {
        if (device == null)
        {
            D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport,
                [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0],
                out device, out context).CheckError();
            using var mt = device!.QueryInterfaceOrNull<ID3D11Multithread>();
            mt?.SetMultithreadProtected(true);
        }
        if (w == width && h == height && target != null)
            return;
        ReleaseTextures();
        target = device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1,
            BindFlags.RenderTarget | BindFlags.ShaderResource));
        staging = device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1,
            BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        using (var dxgi = target.QueryInterface<IDXGISurface>())
        {
            Marshal.ThrowExceptionForHR(CreateDirect3D11SurfaceFromDXGISurface(dxgi.NativePointer, out var ptr));
            try
            {
                surface = MarshalInterface<IDirect3DSurface>.FromAbi(ptr);
            }
            finally
            {
                Marshal.Release(ptr);
            }
        }
        width = w;
        height = h;
        pixels = new byte[w * h * 4];
    }

    private void ReleaseTextures()
    {
        (surface as IDisposable)?.Dispose();
        surface = null;
        target?.Dispose();
        target = null;
        staging?.Dispose();
        staging = null;
        width = height = 0;
    }

    /// <summary>Forgets the picture (a new file starts, or the player closes).</summary>
    public void Clear()
    {
        lock (sync)
        {
            epoch++;
            failed = false;
            framePending = false;
            bitmap = null;
        }
        show(null);
    }

    public void Dispose()
    {
        lock (sync)
        {
            disposed = true;
            ReleaseTextures();
            context?.Dispose();
            context = null;
            device?.Dispose();
            device = null;
        }
    }
}
