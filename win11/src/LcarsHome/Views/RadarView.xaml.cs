using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfAnimatedGif;

namespace LcarsHome.Views;

/// <summary>Animated Buienradar rain forecast for the Netherlands, refreshed every 5 minutes.</summary>
public partial class RadarView : UserControl, IPage
{
    // Public Buienradar animation (the 2012 URL in the old code no longer exists).
    private const string RadarUrl =
        "https://image.buienradar.nl/2.0/image/animation/RadarMapRainNL?height=700&width=700&renderBackground=True&renderBranding=False&renderText=True&history=0&forecast=18&skip=1";

    private static readonly HttpClient Http = CreateClient();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMinutes(5) };
    private DateTime lastLoad = DateTime.MinValue;
    private bool loading;

    public string Title => "Radar";

    public RadarView()
    {
        InitializeComponent();
        timer.Tick += async (_, _) => await LoadAsync();
        IsVisibleChanged += (_, _) => { if (IsVisible) timer.Start(); else timer.Stop(); };
    }

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("LcarsHome/0.1");
        return c;
    }

    public async void Refresh()
    {
        if (DateTime.Now - lastLoad > TimeSpan.FromMinutes(4))
            await LoadAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        if (loading)
            return;
        loading = true;
        StatusText.Text = "Loading radar…";
        try
        {
            var bytes = await Http.GetByteArrayAsync(RadarUrl);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(bytes);
            img.EndInit();
            ImageBehavior.SetAnimatedSource(RadarImage, img);
            lastLoad = DateTime.Now;
            StatusText.Text = $"Updated {lastLoad:HH:mm} · source: buienradar.nl";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or NotSupportedException or FileFormatException)
        {
            StatusText.Text = $"Radar unavailable: {ex.Message}";
            LcarsHome.Services.AppServices.Sounds.Play(LcarsHome.Services.SoundService.Error);
        }
        finally
        {
            loading = false;
        }
    }
}
