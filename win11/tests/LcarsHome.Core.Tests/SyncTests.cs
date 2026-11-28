using LcarsHome.Core.Data;
using LcarsHome.Core.HomeAssistant;
using LcarsHome.Core.Models;
using LcarsHome.Core.Sync;

namespace LcarsHome.Core.Tests;

public sealed class SyncTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"lcars-sync-{Guid.NewGuid():N}.db");
    private readonly LcarsDatabase db;
    private readonly FakeHa ha = new();
    private readonly NotesRepository notes;
    private readonly GroceriesRepository groceries;
    private readonly AgendaRepository agenda;
    private readonly HaSync sync;
    private static readonly DateTime Today = DateTime.Today;

    public SyncTests()
    {
        db = new LcarsDatabase(path);
        notes = new NotesRepository(db);
        groceries = new GroceriesRepository(db);
        agenda = new AgendaRepository(db);
        sync = new HaSync(ha, db, new HaSyncOptions
        {
            NotesEntity = "todo.notes",
            GroceriesEntities = ["todo.shop", "", ""],
            Calendars = [new AgendaCalendar("calendar.home", 1, true), new AgendaCalendar("calendar.birthdays", 22, false)],
        });
    }

    public void Dispose()
    {
        try { File.Delete(path); } catch (IOException) { }
    }

    private async Task<SyncResult> Sync()
    {
        var r = await sync.SyncAsync();
        Assert.NotNull(r);
        return r!;
    }

    [Fact]
    public async Task NotesGoBothWays()
    {
        var n = new Note { Text = "Boodschappen\r\nmelk\r\nbrood" };
        notes.Save(n);
        await Sync();
        var item = Assert.Single(ha.List("todo.notes"));
        Assert.Equal("Boodschappen", item.Summary);
        Assert.Equal("melk\nbrood", item.Description);

        // Changed in Home Assistant
        await ha.UpdateTodoItemAsync("todo.notes", item.Uid, "Boodschappen!", null, null);
        await ha.AddTodoItemAsync("todo.notes", "Bel de garage", null);
        await Sync();
        var all = notes.GetAll();
        Assert.Equal(2, all.Count);
        Assert.Equal("Boodschappen!\nmelk\nbrood", all[0].Text);
        Assert.Equal("Bel de garage", all[1].Text);

        // Deleted here
        notes.Delete(all[1].Id);
        await Sync();
        Assert.Single(ha.List("todo.notes"));

        // Completed in Home Assistant: gone here
        await ha.UpdateTodoItemAsync("todo.notes", item.Uid, null, null, "completed");
        await Sync();
        Assert.Empty(notes.GetAll());

        // Nothing changes on a quiet round
        var quiet = await Sync();
        Assert.Equal(0, quiet.LocalChanges + quiet.RemoteChanges);
    }

    [Fact]
    public async Task EmptyNotesStayLocal()
    {
        notes.Save(new Note { Text = "  " });
        await Sync();
        Assert.Empty(ha.List("todo.notes"));
    }

    [Fact]
    public async Task SwappingNotesSwapsTheirText()
    {
        var a = new Note { Text = "A" };
        var b = new Note { Text = "B" };
        notes.Save(a);
        notes.Save(b);
        await Sync();
        notes.Swap(a, b);
        await Sync();
        Assert.Equal(new[] { "B", "A" }, ha.List("todo.notes").Select(i => i.Summary));
    }

    [Fact]
    public async Task GroceriesCountsAndCheckingOff()
    {
        groceries.Set("Melk", 0, 3, countUse: true);
        groceries.Set("Kaas", 1, 1, countUse: true); // list 2 isn't coupled
        await Sync();
        var item = Assert.Single(ha.List("todo.shop"));
        Assert.Equal("3x Melk", item.Summary);

        await ha.AddTodoItemAsync("todo.shop", "2 x Eieren", null);
        await ha.AddTodoItemAsync("todo.shop", "Brood", null);
        await Sync();
        var list = groceries.GetList(0);
        Assert.Equal(new[] { "Brood:1", "Eieren:2", "Melk:3" }, list.Select(g => $"{g.Name}:{g.Count}"));
        Assert.Contains(groceries.GetSuggestions(), s => s.Name == "Brood");

        groceries.Delete("Melk", 0);
        groceries.Set("Brood", 0, 2, countUse: false);
        await Sync();
        Assert.Equal("completed", ha.List("todo.shop").Single(i => i.Uid == item.Uid).Status);
        Assert.Contains(ha.List("todo.shop"), i => i.Summary == "2x Brood");
    }

    [Fact]
    public async Task FirstSyncCouplesExistingItemsInsteadOfCopying()
    {
        groceries.Set("melk", 0, 1, countUse: true);
        await ha.AddTodoItemAsync("todo.shop", "2x Melk", null);
        await Sync();
        Assert.Single(ha.List("todo.shop"));
        Assert.Equal(2, Assert.Single(groceries.GetList(0)).Count);
    }

    [Fact]
    public async Task HomeAssistantOfflineChangesNothing()
    {
        notes.Save(new Note { Text = "Hallo" });
        ha.Offline = true;
        var r = await Sync();
        Assert.NotEmpty(r.Errors);
        Assert.Single(notes.GetAll());
        ha.Offline = false;
        await Sync();
        Assert.Single(ha.List("todo.notes"));
    }

    [Fact]
    public async Task AgendaItemsGoToTheWritableCalendar()
    {
        var item = new AgendaItem { Description = "Tandarts", Start = Today.AddDays(2).AddHours(10), Duration = TimeSpan.FromHours(1), AlarmMinutesBefore = 15, ColorIndex = 1 };
        agenda.Save(item);
        await Sync();
        var ev = Assert.Single(ha.Cal("calendar.home")).Event;
        Assert.Equal("Tandarts", ev.Summary);
        Assert.Equal(item.Start, ev.Start);
        Assert.Equal("LCARS: alarm=15", ev.Description);

        // Moved here
        item.Start = item.Start.AddHours(2);
        agenda.Save(item);
        await Sync();
        Assert.Equal(item.Start, Assert.Single(ha.Cal("calendar.home")).Event.Start);

        // Deleted here
        agenda.Delete(item.Id);
        await Sync();
        Assert.Empty(ha.Cal("calendar.home"));
    }

    [Fact]
    public async Task CalendarsWithoutUpdateAreChangedByDeleteAndCreate()
    {
        ha.Features["calendar.home"] = HaFeatures.Create | HaFeatures.Delete;
        await ha.CreateEventAsync("calendar.home", new HaNewEvent("Kapper", Today.AddDays(1).AddHours(9), Today.AddDays(1).AddHours(10), false, "Bij Anja", null));
        await Sync();
        var local = Assert.Single(agenda.GetAll());
        Assert.Equal(1, local.ColorIndex);
        local.Description = "Kapper (verzet)";
        agenda.Save(local);
        await Sync();
        var ev = Assert.Single(ha.Cal("calendar.home")).Event;
        Assert.Equal("Kapper (verzet)", ev.Summary);
        Assert.Equal("Bij Anja", ev.Description); // its description is kept
        var quiet = await Sync();
        Assert.Equal(0, quiet.LocalChanges + quiet.RemoteChanges);
    }

    [Fact]
    public async Task ReadOnlyCalendarsWin()
    {
        await ha.CreateEventAsync("calendar.birthdays", new HaNewEvent("Opa", new DateTime(2020, Today.Month, 1), new DateTime(2020, Today.Month, 2), true, null, "FREQ=YEARLY"));
        await Sync();
        var local = Assert.Single(agenda.GetAll());
        Assert.Equal(Recurrence.Annually, local.Recurrence);
        Assert.False(local.CountYears);
        Assert.Equal(22, local.ColorIndex);

        local.Description = "Opa jarig";
        agenda.Save(local);
        var r = await Sync();
        Assert.NotEmpty(r.Errors);
        Assert.Equal("Opa", Assert.Single(agenda.GetAll()).Description);

        agenda.Delete(local.Id);
        await Sync();
        Assert.Single(agenda.GetAll());
        Assert.Single(ha.Cal("calendar.birthdays"));
    }

    [Fact]
    public async Task AnnualItemsKeepTheirFirstYear()
    {
        var item = new AgendaItem { Description = "Trouwdag", Start = new DateTime(2001, 5, 4), Duration = TimeSpan.FromDays(1), Recurrence = Recurrence.Annually, ColorIndex = 1 };
        agenda.Save(item);
        await Sync();
        var ev = Assert.Single(ha.Cal("calendar.home")).Event;
        Assert.Equal("FREQ=YEARLY", ev.Rrule);
        Assert.True(ev.AllDay);
        Assert.Equal("LCARS: since=2001-05-04", ev.Description);

        // A fresh LCARS reads it back with the year count
        var remote = AgendaAdapter.Group(new AgendaCalendar("calendar.home", 1, true),
            await ha.GetEventsAsync("calendar.home", Today.AddDays(-31), Today.AddDays(400)));
        var back = AgendaAdapter.ToLocal(Assert.Single(remote));
        Assert.Equal(new DateTime(2001, 5, 4), back.Start);
        Assert.True(back.CountYears);
        var quiet = await Sync();
        Assert.Equal(0, quiet.LocalChanges + quiet.RemoteChanges);
    }

    [Fact]
    public async Task ManyDeletesAtOnceAreHeldBack()
    {
        for (int i = 0; i < 12; i++)
            notes.Save(new Note { Text = "Note " + i });
        await Sync();
        foreach (var n in notes.GetAll())
            notes.Delete(n.Id);
        var r = await Sync();
        Assert.Contains(r.Errors, e => e.Contains("not deleting"));
        Assert.Equal(12, ha.List("todo.notes").Count);
    }

    [Theory]
    [InlineData("FREQ=WEEKLY", Recurrence.Weekly)]
    [InlineData("FREQ=WEEKLY;WKST=TU", Recurrence.Weekly)]
    [InlineData("FREQ=WEEKLY;BYDAY=SU", Recurrence.Weekly)]
    [InlineData("FREQ=WEEKLY;BYDAY=MO,TU,TH,FR", Recurrence.None)]
    [InlineData("FREQ=WEEKLY;UNTIL=20261209T035959Z", Recurrence.None)]
    [InlineData("FREQ=YEARLY", Recurrence.Annually)]
    [InlineData("FREQ=DAILY", Recurrence.None)]
    public void Rrules(string rrule, Recurrence expected)
    {
        Assert.Equal(expected, AgendaAdapter.FromRrule(rrule, new DateTime(2026, 11, 29, 11, 30, 0))); // a Sunday
    }

    [Fact]
    public void MetaRoundTrip()
    {
        var d = AgendaAdapter.WriteMeta("Bij Anja", new AgendaAdapter.Meta(21, 15, null));
        Assert.Equal("Bij Anja\nLCARS: color=21 alarm=15", d);
        var (text, meta) = AgendaAdapter.ReadMeta(d);
        Assert.Equal("Bij Anja", text);
        Assert.Equal(21, meta.Color);
        Assert.Equal(15, meta.Alarm);
    }
}
