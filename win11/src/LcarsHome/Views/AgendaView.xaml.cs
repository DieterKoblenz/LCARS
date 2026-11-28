using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LcarsHome.Core.Models;
using LcarsHome.Services;

namespace LcarsHome.Views;

public partial class AgendaView : UserControl, IPage
{
    private static readonly string[] TimeFormats = { "H:mm", "HH:mm", "H.mm", "HH.mm", "Hmm", "HHmm", "H" };

    private DateTime weekStart;
    private AgendaItem? editing;

    public string Title => "Agenda";

    public sealed record DayRow(DateTime Date, string Header, Brush HeaderBrush, List<ItemRow> Items);
    public sealed record ItemRow(AgendaOccurrence Occurrence, string Time, string Text, Brush Color);

    public AgendaView()
    {
        InitializeComponent();
        weekStart = StartOfWeek(DateTime.Today);

        for (int i = 0; i < Palette.AgendaColors.Length; i++)
        {
            ColorPanel.Children.Add(new RadioButton
            {
                Style = (Style)FindResource("SwatchOption"),
                GroupName = "Color",
                Tag = i,
                Background = Palette.AgendaBrush(i),
            });
        }

        StartNew(DateTime.Today);
    }

    public void Refresh()
    {
        var culture = CultureInfo.CurrentCulture;
        var weekEnd = weekStart.AddDays(7);
        int week = ISOWeek.GetWeekOfYear(weekStart);
        WeekLabel.Text = $"WEEK {week} · {weekStart.ToString("d MMM", culture).ToUpper(culture)} – {weekEnd.AddDays(-1).ToString("d MMM yyyy", culture).ToUpper(culture)}";

        var occ = AppServices.Agenda.GetOccurrences(weekStart, weekEnd);
        var today = DateTime.Today;
        var days = new List<DayRow>();
        for (int i = 0; i < 7; i++)
        {
            var date = weekStart.AddDays(i);
            var items = occ.Where(o => o.Start.Date == date || (o.Start.Date < date && o.End > date))
                .Select(o => new ItemRow(o, TimeLabel(o, date), o.DisplayText, Palette.AgendaBrush(o.Item.ColorIndex)))
                .ToList();
            var header = date.ToString("ddd d", culture).ToUpper(culture);
            var brush = (Brush)FindResource(date == today ? "Orange" : date < today ? "Dim" : "Lilac");
            days.Add(new DayRow(date, header, brush, items));
        }
        Days.ItemsSource = days;
    }

    private static string TimeLabel(AgendaOccurrence o, DateTime day)
    {
        if (IsAllDay(o.Item))
            return "ALL DAY";
        if (o.Start.Date < day)
            return "…" + (o.End.Date == day ? $" – {o.End:HH:mm}" : "");
        return o.Item.Duration > TimeSpan.Zero && o.End.Date == o.Start.Date
            ? $"{o.Start:HH:mm}–{o.End:HH:mm}"
            : o.Start.ToString("HH:mm");
    }

    private static bool IsAllDay(AgendaItem i) => i.Start.TimeOfDay == TimeSpan.Zero && i.Duration == TimeSpan.FromDays(1);

    private static DateTime StartOfWeek(DateTime d)
    {
        // Monday-based weeks, as used in the Netherlands.
        int diff = ((int)d.DayOfWeek + 6) % 7;
        return d.Date.AddDays(-diff);
    }

    private void PrevWeek_Click(object sender, RoutedEventArgs e) { weekStart = weekStart.AddDays(-7); Refresh(); }
    private void NextWeek_Click(object sender, RoutedEventArgs e) { weekStart = weekStart.AddDays(7); Refresh(); }
    private void Today_Click(object sender, RoutedEventArgs e) { weekStart = StartOfWeek(DateTime.Today); Refresh(); }

    private void Day_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: DateTime date })
            StartNew(date);
    }

    private void Occurrence_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: AgendaOccurrence occ })
            Edit(occ.Item);
    }

    private void New_Click(object sender, RoutedEventArgs e) => StartNew(DateTime.Today);

    private void StartNew(DateTime date)
    {
        var start = date.Date.AddHours(date.Date == DateTime.Today ? Math.Min(23, DateTime.Now.Hour + 1) : 9);
        Edit(new AgendaItem { Start = start, Duration = TimeSpan.FromHours(1) });
        DescriptionBox.Focus();
    }

    private void Edit(AgendaItem item)
    {
        editing = item.Clone();
        EditorTitle.Text = item.Id == 0 ? "NEW APPOINTMENT" : item.Recurrence == Recurrence.None ? "EDIT APPOINTMENT" : "EDIT SERIES";
        DescriptionBox.Text = item.Description;
        DateBox.Text = item.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var allDay = IsAllDay(item);
        AllDayBox.IsChecked = allDay;
        StartBox.Text = item.Start.ToString("HH:mm", CultureInfo.InvariantCulture);
        EndBox.Text = (item.Start + item.Duration).ToString("HH:mm", CultureInfo.InvariantCulture);
        Select(RecurrencePanel, ((int)item.Recurrence).ToString(CultureInfo.InvariantCulture));
        Select(AlarmPanel, item.AlarmMinutesBefore?.ToString(CultureInfo.InvariantCulture) ?? "");
        Select(ColorPanel, item.ColorIndex);
        DeleteButton.IsEnabled = item.Id != 0;
        ShowError(null);
    }

    private static void Select(Panel panel, object tag)
    {
        foreach (RadioButton rb in panel.Children)
            rb.IsChecked = Equals(rb.Tag, tag);
    }

    private static object? Selected(Panel panel) =>
        panel.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true)?.Tag;

    private void AllDay_Changed(object sender, RoutedEventArgs e)
    {
        StartBox.IsEnabled = EndBox.IsEnabled = AllDayBox.IsChecked != true;
    }

    private void ShowError(string? message)
    {
        ErrorText.Text = message ?? "";
        ErrorText.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        if (message != null)
            AppServices.Sounds.Play(SoundService.Error);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (editing == null)
            return;

        var description = DescriptionBox.Text.Trim();
        if (description.Length == 0)
        {
            ShowError("Enter a description.");
            return;
        }
        if (!DateTime.TryParseExact(DateBox.Text.Trim(), new[] { "yyyy-MM-dd", "d-M-yyyy", "d/M/yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            ShowError("Date must look like 2026-11-28.");
            return;
        }

        DateTime start;
        TimeSpan duration;
        if (AllDayBox.IsChecked == true)
        {
            start = date.Date;
            duration = TimeSpan.FromDays(1);
        }
        else
        {
            if (!TryParseTime(StartBox.Text, out var st) || !TryParseTime(EndBox.Text, out var et))
            {
                ShowError("Times must look like 09:30.");
                return;
            }
            start = date.Date + st;
            duration = et - st;
            if (duration < TimeSpan.Zero)
                duration += TimeSpan.FromDays(1); // ends after midnight
        }

        editing.Description = description;
        editing.Start = DateTime.SpecifyKind(start, DateTimeKind.Local);
        editing.Duration = duration;
        editing.Recurrence = (Recurrence)int.Parse((string)Selected(RecurrencePanel)!, CultureInfo.InvariantCulture);
        var alarm = (string?)Selected(AlarmPanel);
        editing.AlarmMinutesBefore = string.IsNullOrEmpty(alarm) ? null : int.Parse(alarm, CultureInfo.InvariantCulture);
        editing.ColorIndex = Selected(ColorPanel) is int c ? c : 0;

        AppServices.Agenda.Save(editing);
        AppServices.Sounds.Play(SoundService.Confirm);
        AppServices.NotifyDataChanged();

        weekStart = StartOfWeek(editing.Start);
        Refresh();
        Edit(editing);
    }

    private static bool TryParseTime(string text, out TimeSpan time)
    {
        time = default;
        if (!DateTime.TryParseExact(text.Trim(), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
            return false;
        time = t.TimeOfDay;
        return true;
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (editing == null || editing.Id == 0)
            return;
        var what = editing.Recurrence == Recurrence.None ? "this appointment" : "every occurrence of this appointment";
        if (MessageBox.Show(Window.GetWindow(this), $"Delete {what}?", "LCARS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        AppServices.Agenda.Delete(editing.Id);
        AppServices.NotifyDataChanged();
        Refresh();
        StartNew(DateTime.Today);
    }
}
