using LcarsHome.Core.Data;
using LcarsHome.Core.Models;
using CoreAgendaItem = LcarsHome.Core.Models.AgendaItem;

namespace LcarsHome.Gluon;

// The original's data classes (AgendaItem, NoteItem, GroceriesItem and their managers), kept
// with the same fields and methods so the ported panel code reads like the original.
// They store into the SQLite repositories of LcarsHome.Core instead of MySQL.

public enum AgendaItemRecur
{
    None = 0,
    Weekly = 1,
    Monthly = 2,
    Annually = 3,
}

public struct AgendaItem
{
    public long id;
    public ColorIndex color;
    public string description;
    public DateTime originstartdate;
    public DateTime startdate;
    public TimeSpan duration;
    public bool alarm;
    public DateTime alarmdate;
    public AgendaItemRecur recur;
    public int recursions;
    /// <summary>Set for annual series from Home Assistant whose first year is unknown.</summary>
    public bool nocountyears;

    public override string ToString() =>
        recur == AgendaItemRecur.Annually && !nocountyears ? description + " - " + recursions : description;

    internal static AgendaItem FromOccurrence(AgendaOccurrence o)
    {
        var i = o.Item;
        var item = new AgendaItem
        {
            id = i.Id,
            color = (ColorIndex)i.ColorIndex,
            description = i.Description,
            originstartdate = i.Start,
            startdate = o.Start,
            duration = i.Duration,
            alarm = i.AlarmMinutesBefore.HasValue,
            recur = (AgendaItemRecur)(int)i.Recurrence,
            recursions = o.Recursions,
            nocountyears = !i.CountYears,
        };
        item.alarmdate = item.alarm ? o.Start.AddMinutes(-i.AlarmMinutesBefore!.Value) : o.Start;
        return item;
    }

    internal CoreAgendaItem ToCore() => new()
    {
        Id = id,
        ColorIndex = (int)color,
        Description = description ?? "",
        // Editing an occurrence of a recurring item moves the whole series, like the original.
        Start = startdate,
        Duration = duration,
        Recurrence = (Recurrence)(int)recur,
        CountYears = !nocountyears,
        AlarmMinutesBefore = alarm ? (int)Math.Round((startdate - alarmdate).TotalMinutes) : null,
    };
}

public sealed class AgendaManager(AgendaRepository repo)
{
    /// <summary>All items in the range (recurring items expanded), sorted by start date.</summary>
    public List<AgendaItem> GetItems(DateTime from, DateTime to)
    {
        var list = repo.GetOccurrences(from, to.AddTicks(1)).Select(AgendaItem.FromOccurrence).ToList();
        list.Sort((a, b) => a.startdate.CompareTo(b.startdate));
        return list;
    }

    public bool AddOrUpdateItem(AgendaItem i)
    {
        repo.Save(i.ToCore());
        GluonApp.DataChanged();
        return true;
    }

    public bool RemoveItem(AgendaItem i)
    {
        repo.Delete(i.id);
        GluonApp.DataChanged();
        return true;
    }
}

public struct NoteItem
{
    public long id;
    public string note;

    public override string ToString() => note;

    private Note ToCore() => new() { Id = id, Text = note ?? "" };

    public bool SqlInsert()
    {
        var n = ToCore();
        n.Id = 0;
        GluonApp.NotesRepo.Save(n);
        id = n.Id;
        GluonApp.DataChanged();
        return true;
    }

    public bool SqlUpdate()
    {
        GluonApp.NotesRepo.Save(ToCore());
        GluonApp.DataChanged();
        return true;
    }

    public bool SqlDelete()
    {
        GluonApp.NotesRepo.Delete(id);
        GluonApp.DataChanged();
        return true;
    }

    /// <summary>The original swapped the ids of two notes; swapping their texts gives the same order.</summary>
    public static bool SqlSwap(NoteItem first, NoteItem second)
    {
        GluonApp.NotesRepo.Swap(first.ToCore(), second.ToCore());
        GluonApp.DataChanged();
        return true;
    }
}

public sealed class NotesManager(NotesRepository repo)
{
    public List<NoteItem> GetAllItems() =>
        repo.GetAll().Select(n => new NoteItem { id = n.Id, note = n.Text }).ToList();

    public bool DeleteEmptyNotes()
    {
        var removed = repo.DeleteEmptyNotes();
        if (removed)
            GluonApp.DataChanged();
        return removed;
    }
}

public struct GroceriesItem
{
    public string name;
    public long count;
    public int list;

    public override string ToString() => name;

    /// <summary>Inserts or sets the count; with increasecount the item's use count goes up too.</summary>
    public bool SqlUpdateOrInsert(bool increasecount)
    {
        GluonApp.GroceriesRepo.Set(name, list, count, increasecount);
        GluonApp.DataChanged();
        return true;
    }

    public bool SqlDelete()
    {
        GluonApp.GroceriesRepo.Delete(name, list);
        GluonApp.DataChanged();
        return true;
    }
}

public sealed class GroceriesManager(GroceriesRepository repo)
{
    public bool DeleteAllItems(int list)
    {
        repo.Clear(list);
        GluonApp.DataChanged();
        return true;
    }

    public List<GroceriesItem> GetAllItems(int list) =>
        repo.GetList(list).Select(g => new GroceriesItem { name = g.Name, count = g.Count, list = list }).ToList();

    public List<GroceriesItem> GetMostUsedItems() =>
        repo.GetSuggestions().Select(s => new GroceriesItem { name = s.Name, count = s.TimesUsed }).ToList();

    public List<GroceriesItem> GetRecentlyUsedItems() =>
        repo.GetSuggestions(mostRecent: true).Select(s => new GroceriesItem { name = s.Name, count = s.TimesUsed }).ToList();

    public void AddOrUpdateItem(GroceriesItem item, bool increasecount)
    {
        repo.Set(item.name, item.list, item.count, increasecount);
        GluonApp.DataChanged();
    }
}
