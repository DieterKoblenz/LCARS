using LcarsHome.Core.Data;
using LcarsHome.Core.Models;

namespace LcarsHome.Core.Tests;

public sealed class RepositoryTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"lcars-test-{Guid.NewGuid():N}.db");
    private readonly LcarsDatabase db;

    public RepositoryTests() => db = new LcarsDatabase(path);

    public void Dispose() => File.Delete(path);

    [Fact]
    public void Agenda_RoundTripsAndExpands()
    {
        var repo = new AgendaRepository(db);
        var item = new AgendaItem { Description = "Weekly call", Start = new DateTime(2026, 1, 5, 9, 0, 0), Duration = TimeSpan.FromMinutes(30), Recurrence = Recurrence.Weekly, AlarmMinutesBefore = 5, ColorIndex = 3 };
        repo.Save(item);
        Assert.NotEqual(0, item.Id);

        var loaded = Assert.Single(repo.GetAll());
        Assert.Equal(item.Start, loaded.Start);
        Assert.Equal(5, loaded.AlarmMinutesBefore);
        Assert.Equal(3, loaded.ColorIndex);

        Assert.Equal(5, repo.GetOccurrences(new DateTime(2026, 11, 1), new DateTime(2026, 12, 1)).Count);

        item.AlarmMinutesBefore = null;
        repo.Save(item);
        Assert.Null(repo.GetAll()[0].AlarmMinutesBefore);

        repo.Delete(item.Id);
        Assert.Empty(repo.GetAll());
    }

    [Fact]
    public void Agenda_OneOffOutsideRangeIsSkipped()
    {
        var repo = new AgendaRepository(db);
        repo.Save(new AgendaItem { Description = "old", Start = new DateTime(2025, 1, 1), Duration = TimeSpan.FromHours(1) });
        repo.Save(new AgendaItem { Description = "now", Start = new DateTime(2026, 11, 28, 12, 0, 0), Duration = TimeSpan.FromHours(1) });
        var occ = Assert.Single(repo.GetOccurrences(new DateTime(2026, 11, 28), new DateTime(2026, 11, 29)));
        Assert.Equal("now", occ.Item.Description);
    }

    [Fact]
    public void Notes_SaveUpdateDelete()
    {
        var repo = new NotesRepository(db);
        var n = new Note { Text = "Buy paint\nwhite, 2 litres" };
        repo.Save(n);
        Assert.Equal("Buy paint", Assert.Single(repo.GetAll()).Title);
        n.Text = "Changed";
        repo.Save(n);
        Assert.Equal("Changed", repo.GetAll()[0].Text);
        repo.Delete(n.Id);
        Assert.Empty(repo.GetAll());
    }

    [Fact]
    public void Groceries_CountsAndSuggestions()
    {
        var repo = new GroceriesRepository(db);
        repo.Add("Milk", now: new DateTime(2026, 1, 1));
        repo.Add("milk", now: new DateTime(2026, 1, 2));
        repo.Add("Bread", now: new DateTime(2026, 1, 3));

        var list = repo.GetList();
        Assert.Equal(2, list.Count);
        Assert.Equal(2, list.Single(i => i.Name.Equals("milk", StringComparison.OrdinalIgnoreCase)).Count);

        // Remove One in the original sets the count one lower and keeps the item, even at 0.
        repo.Set("Milk", 0, 1, countUse: false);
        repo.Set("Bread", 0, 0, countUse: false);
        Assert.Equal(new[] { 0, 1 }, repo.GetList().Select(i => i.Count).ToArray());

        repo.Clear();
        Assert.Empty(repo.GetList());

        // History survives clearing the list.
        Assert.Equal("Milk", repo.GetSuggestions(10)[0].Name);
        Assert.Equal("Bread", repo.GetSuggestions(10, mostRecent: true)[0].Name);
    }

    [Fact]
    public void Groceries_ThreeSeparateLists()
    {
        var repo = new GroceriesRepository(db);
        repo.Set("Milk", 0, 2, countUse: true);
        repo.Set("Milk", 1, 5, countUse: true);
        repo.Set("Nails", 2, 100, countUse: false);

        Assert.Equal(2, Assert.Single(repo.GetList(0)).Count);
        Assert.Equal(5, Assert.Single(repo.GetList(1)).Count);
        Assert.Equal("Nails", Assert.Single(repo.GetList(2)).Name);

        repo.Delete("Milk", 1);
        Assert.Empty(repo.GetList(1));
        Assert.Single(repo.GetList(0));

        repo.Clear(0);
        Assert.Empty(repo.GetList(0));
        Assert.Single(repo.GetList(2));

        // Only uses counted with countUse go into the history.
        var s = Assert.Single(repo.GetSuggestions());
        Assert.Equal(("Milk", 2), (s.Name, s.TimesUsed));
    }

    [Fact]
    public void Notes_OrderedByIdSwapAndDeleteEmpty()
    {
        var repo = new NotesRepository(db);
        var a = new Note { Text = "first" };
        var b = new Note { Text = "  " };
        var c = new Note { Text = "third" };
        repo.Save(a);
        repo.Save(b);
        repo.Save(c);

        repo.Swap(a, c);
        Assert.Equal(new[] { "third", "  ", "first" }, repo.GetAll().Select(n => n.Text).ToArray());
        Assert.Equal("third", a.Text);

        Assert.True(repo.DeleteEmptyNotes());
        Assert.Equal(2, repo.GetAll().Count);
        Assert.False(repo.DeleteEmptyNotes());
    }

    [Fact]
    public void Migration_FromVersion1_KeepsGroceriesOnListOne()
    {
        var oldPath = Path.Combine(Path.GetTempPath(), $"lcars-v1-{Guid.NewGuid():N}.db");
        try
        {
            using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={oldPath};Pooling=False"))
            {
                conn.Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE agenda (id INTEGER PRIMARY KEY AUTOINCREMENT, description TEXT NOT NULL, start_ticks INTEGER NOT NULL,
                        duration_ticks INTEGER NOT NULL, recurrence INTEGER NOT NULL DEFAULT 0, alarm_minutes INTEGER NULL, color INTEGER NOT NULL DEFAULT 0);
                    CREATE TABLE groceries (name TEXT NOT NULL COLLATE NOCASE PRIMARY KEY, count INTEGER NOT NULL);
                    CREATE TABLE groceries_history (name TEXT NOT NULL COLLATE NOCASE PRIMARY KEY, times_used INTEGER NOT NULL, last_used_ticks INTEGER NOT NULL);
                    INSERT INTO groceries VALUES ('Eggs', 12);
                    PRAGMA user_version = 1;
                    """;
                cmd.ExecuteNonQuery();
            }

            var repo = new GroceriesRepository(new LcarsDatabase(oldPath));
            var item = Assert.Single(repo.GetList(0));
            Assert.Equal(("Eggs", 12), (item.Name, item.Count));
            Assert.Empty(repo.GetList(1));
        }
        finally
        {
            File.Delete(oldPath);
        }
    }

    [Fact]
    public void Groceries_IgnoresBlankNames()
    {
        var repo = new GroceriesRepository(db);
        repo.Add("   ");
        Assert.Empty(repo.GetList());
    }
}
