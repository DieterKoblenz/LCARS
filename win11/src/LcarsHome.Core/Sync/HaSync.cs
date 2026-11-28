using LcarsHome.Core.Data;
using LcarsHome.Core.HomeAssistant;

namespace LcarsHome.Core.Sync;

/// <summary>Which Home Assistant entities LCARS is coupled to. Empty entries stay local.</summary>
public sealed class HaSyncOptions
{
    public string NotesEntity { get; set; } = "";
    /// <summary>To-do lists for shopping lists 1, 2 and 3.</summary>
    public string[] GroceriesEntities { get; set; } = ["", "", ""];
    public List<AgendaCalendar> Calendars { get; set; } = [];
}

/// <summary>Runs one sync round over notes, the shopping lists and the agenda.</summary>
public sealed class HaSync(IHaClient ha, LcarsDatabase db, HaSyncOptions options)
{
    private readonly SyncEngine engine = new(new LinkStore(db));
    private bool running;

    public HaSyncOptions Options => options;
    public DateTime? LastSuccess { get; private set; }
    public string? LastError { get; private set; }

    /// <summary>Null when a round was already running.</summary>
    public async Task<SyncResult?> SyncAsync(CancellationToken ct = default)
    {
        if (running)
            return null;
        running = true;
        var result = new SyncResult();
        try
        {
            async Task Run<TL, TR>(SyncAdapter<TL, TR> a) where TL : class where TR : class
            {
                try
                {
                    await engine.SyncAsync(a, result, ct);
                }
                catch (HaException e)
                {
                    // Home Assistant unreachable or the entity missing: try again next round.
                    result.Errors.Add($"{a.Kind}: {e.Message}");
                }
            }

            if (!string.IsNullOrWhiteSpace(options.NotesEntity))
                await Run(new NotesAdapter(ha, new NotesRepository(db), options.NotesEntity.Trim()));
            for (int i = 0; i < options.GroceriesEntities.Length && i < GroceriesRepository.ListCount; i++)
            {
                if (!string.IsNullOrWhiteSpace(options.GroceriesEntities[i]))
                    await Run(new GroceriesAdapter(ha, new GroceriesRepository(db), i, options.GroceriesEntities[i].Trim()));
            }
            if (options.Calendars.Count > 0)
                await Run(new AgendaAdapter(ha, new AgendaRepository(db), options.Calendars));

            LastError = result.Errors.LastOrDefault();
            if (result.Errors.Count == 0)
                LastSuccess = DateTime.Now;
            return result;
        }
        finally
        {
            running = false;
        }
    }
}
