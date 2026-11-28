using LcarsHome.Core.Data;

namespace LcarsHome.Services;

/// <summary>Shared app-wide services. Small app, so a static holder instead of a DI container.</summary>
public static class AppServices
{
    public static LcarsDatabase Database { get; private set; } = null!;
    public static AgendaRepository Agenda { get; private set; } = null!;
    public static NotesRepository Notes { get; private set; } = null!;
    public static GroceriesRepository Groceries { get; private set; } = null!;
    public static SoundService Sounds { get; private set; } = null!;

    /// <summary>Raised after any view changes stored data, so other views can refresh.</summary>
    public static event Action? DataChanged;

    public static void Initialize(string databasePath)
    {
        Database = new LcarsDatabase(databasePath);
        Agenda = new AgendaRepository(Database);
        Notes = new NotesRepository(Database);
        Groceries = new GroceriesRepository(Database);
        Sounds = new SoundService();
    }

    public static void NotifyDataChanged() => DataChanged?.Invoke();
}
