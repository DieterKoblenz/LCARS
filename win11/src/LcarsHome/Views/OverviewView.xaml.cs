using System.Globalization;
using System.Windows.Controls;
using System.Windows.Media;
using LcarsHome.Services;

namespace LcarsHome.Views;

public partial class OverviewView : UserControl, IPage
{
    public string Title => "Overview";

    public OverviewView()
    {
        InitializeComponent();
        AppServices.DataChanged += () => { if (IsVisible) Refresh(); };
    }

    public sealed record Row(string When, string Text, Brush Color);

    public void Refresh()
    {
        var now = DateTime.Now;
        var today = now.Date;
        var occ = AppServices.Agenda.GetOccurrences(now, today.AddDays(8));
        var culture = CultureInfo.CurrentCulture;

        Upcoming.ItemsSource = occ.Take(30).Select(o => new Row(
            o.Start.Date == today ? $"TODAY {o.Start:HH:mm}"
            : o.Start.Date == today.AddDays(1) ? $"TOMORROW {o.Start:HH:mm}"
            : o.Start.ToString("ddd d MMM HH:mm", culture).ToUpper(culture),
            o.DisplayText,
            Palette.AgendaBrush(o.Item.ColorIndex))).ToList();
        NoAgenda.Visibility = occ.Count == 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

        TodayCount.Text = AppServices.Agenda.GetOccurrences(today, today.AddDays(1)).Count.ToString(culture);
        GroceryCount.Text = AppServices.Groceries.GetList().Sum(g => g.Count).ToString(culture);
        var notes = AppServices.Notes.GetAll();
        NoteCount.Text = notes.Count.ToString(culture);
        LatestNote.Text = notes.FirstOrDefault()?.Text ?? "";
    }
}
