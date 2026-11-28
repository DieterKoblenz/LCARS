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
        repo.Add("Milk", new DateTime(2026, 1, 1));
        repo.Add("milk", new DateTime(2026, 1, 2));
        repo.Add("Bread", new DateTime(2026, 1, 3));

        var list = repo.GetList();
        Assert.Equal(2, list.Count);
        Assert.Equal(2, list.Single(i => i.Name.Equals("milk", StringComparison.OrdinalIgnoreCase)).Count);

        repo.RemoveOne("Milk");
        repo.RemoveOne("Bread");
        Assert.Equal(1, Assert.Single(repo.GetList()).Count);

        repo.Clear();
        Assert.Empty(repo.GetList());

        // History survives clearing the list.
        Assert.Equal("Milk", repo.GetSuggestions(10)[0].Name);
        Assert.Equal("Bread", repo.GetSuggestions(10, mostRecent: true)[0].Name);
    }

    [Fact]
    public void Groceries_IgnoresBlankNames()
    {
        var repo = new GroceriesRepository(db);
        repo.Add("   ");
        Assert.Empty(repo.GetList());
    }
}
