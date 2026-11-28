using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LcarsHome.Services;

namespace LcarsHome.Views;

public partial class GroceriesView : UserControl, IPage
{
    public string Title => "Groceries";

    public GroceriesView() => InitializeComponent();

    public sealed record Row(string Name, string Label);

    public void Refresh()
    {
        var list = AppServices.Groceries.GetList();
        ItemsList.ItemsSource = list.Select(g => new Row(g.Name, g.Count > 1 ? $"{g.Name}   × {g.Count}" : g.Name)).ToList();
        EmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Suggestions.ItemsSource = AppServices.Groceries.GetSuggestions(40, mostRecent: FrequentOption.IsChecked != true);
    }

    private void Add(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;
        AppServices.Groceries.Add(name);
        AppServices.Sounds.Play(SoundService.Confirm);
        AppServices.NotifyDataChanged();
        Refresh();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        Add(NewItem.Text);
        NewItem.Clear();
        NewItem.Focus();
    }

    private void NewItem_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Add_Click(sender, e);
            e.Handled = true;
        }
    }

    private void Suggestion_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string name })
            Add(name);
    }

    private void RemoveOne_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string name })
        {
            AppServices.Groceries.RemoveOne(name);
            AppServices.NotifyDataChanged();
            Refresh();
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(Window.GetWindow(this), "Clear the whole shopping list?", "LCARS", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        AppServices.Groceries.Clear();
        AppServices.NotifyDataChanged();
        Refresh();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var lines = AppServices.Groceries.GetList().Select(g => g.Count > 1 ? $"{g.Count}x {g.Name}" : g.Name);
        Clipboard.SetText(string.Join(Environment.NewLine, lines));
    }

    private void SuggestMode_Checked(object sender, RoutedEventArgs e)
    {
        if (IsLoaded)
            Refresh();
    }
}
