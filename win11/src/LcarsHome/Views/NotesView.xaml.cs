using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LcarsHome.Core.Models;
using LcarsHome.Services;

namespace LcarsHome.Views;

public partial class NotesView : UserControl, IPage
{
    private Note? current;
    private bool loading;
    private bool dirty;
    private readonly DispatcherTimer autosave = new() { Interval = TimeSpan.FromSeconds(2) };

    public string Title => "Notes";

    public NotesView()
    {
        InitializeComponent();
        autosave.Tick += (_, _) => { autosave.Stop(); SaveCurrent(); };
        Unloaded += (_, _) => SaveCurrent();
    }

    public void Refresh() => Reload(current?.Id);

    private void Reload(long? selectId)
    {
        var notes = AppServices.Notes.GetAll();
        loading = true;
        NoteList.ItemsSource = notes;
        var sel = notes.FirstOrDefault(n => n.Id == selectId) ?? notes.FirstOrDefault();
        NoteList.SelectedItem = sel;
        loading = false;
        Show(sel);
    }

    private void Show(Note? note)
    {
        current = note;
        loading = true;
        Editor.Text = note?.Text ?? "";
        loading = false;
        dirty = false;
        Editor.IsEnabled = SaveButton.IsEnabled = DeleteButton.IsEnabled = note != null;
        SavedText.Text = "";
    }

    private void NoteList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading)
            return;
        SaveCurrent();
        Show(NoteList.SelectedItem as Note);
    }

    private void Editor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (loading || current == null)
            return;
        dirty = true;
        SavedText.Text = "";
        autosave.Stop();
        autosave.Start();
    }

    private void SaveCurrent()
    {
        if (current == null || !dirty)
            return;
        current.Text = Editor.Text;
        AppServices.Notes.Save(current);
        dirty = false;
        SavedText.Text = $"Saved {current.Updated:HH:mm:ss}";
        AppServices.NotifyDataChanged();
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrent();
        var note = new Note { Text = "" };
        AppServices.Notes.Save(note);
        Reload(note.Id);
        Editor.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        dirty = true;
        SaveCurrent();
        Reload(current?.Id);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (current == null)
            return;
        AppServices.Notes.Delete(current.Id);
        current = null;
        dirty = false;
        AppServices.NotifyDataChanged();
        Reload(null);
    }
}
