using LcarsHome.Core.Models;

namespace LcarsHome.Core.Data;

/// <summary>
/// Shopping lists, following the original Gluon GroceriesManager: three numbered lists,
/// plus a history of how often each item was added (for the "most used" quick list).
/// </summary>
public sealed class GroceriesRepository(LcarsDatabase db)
{
    public const int ListCount = 3;

    /// <summary>All items on a list, sorted by name.</summary>
    public List<GroceryItem> GetList(int list = 0)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT name, count FROM groceries WHERE list = $l ORDER BY name COLLATE NOCASE;";
        cmd.Parameters.AddWithValue("$l", list);
        using var r = cmd.ExecuteReader();
        var items = new List<GroceryItem>();
        while (r.Read())
            items.Add(new GroceryItem(r.GetString(0), r.GetInt32(1)));
        return items;
    }

    /// <summary>
    /// Inserts the item or sets its count, like Gluon's SqlUpdateOrInsert. When
    /// <paramref name="countUse"/> is set the item is also counted in the history.
    /// </summary>
    public void Set(string name, int list, long count, bool countUse, DateTime? now = null)
    {
        name = name.Trim();
        if (name.Length == 0)
            return;
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO groceries (name, list, count) VALUES ($n, $l, $c)
                ON CONFLICT(name, list) DO UPDATE SET count = $c;
            """;
        if (countUse)
        {
            cmd.CommandText += """
                INSERT INTO groceries_history (name, times_used, last_used_ticks) VALUES ($n, 1, $t)
                    ON CONFLICT(name) DO UPDATE SET times_used = times_used + 1, last_used_ticks = $t;
                """;
        }
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$l", list);
        cmd.Parameters.AddWithValue("$c", count);
        cmd.Parameters.AddWithValue("$t", (now ?? DateTime.Now).Ticks);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    /// <summary>Adds one of an item to a list (used by tests and simple callers).</summary>
    public void Add(string name, int list = 0, DateTime? now = null)
    {
        var existing = GetList(list).FirstOrDefault(i => string.Equals(i.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        Set(existing?.Name ?? name, list, (existing?.Count ?? 0) + 1, countUse: true, now);
    }

    public void Delete(string name, int list)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM groceries WHERE name = $n AND list = $l;";
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$l", list);
        cmd.ExecuteNonQuery();
    }

    public void Clear(int list = 0)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM groceries WHERE list = $l;";
        cmd.Parameters.AddWithValue("$l", list);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Items ever added, most used first (or most recent first).</summary>
    public List<GrocerySuggestion> GetSuggestions(int max = int.MaxValue, bool mostRecent = false)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = mostRecent
            ? "SELECT name, times_used, last_used_ticks FROM groceries_history ORDER BY last_used_ticks DESC LIMIT $m;"
            : "SELECT name, times_used, last_used_ticks FROM groceries_history ORDER BY times_used DESC, name COLLATE NOCASE LIMIT $m;";
        cmd.Parameters.AddWithValue("$m", max);
        using var r = cmd.ExecuteReader();
        var list = new List<GrocerySuggestion>();
        while (r.Read())
            list.Add(new GrocerySuggestion(r.GetString(0), r.GetInt32(1), new DateTime(r.GetInt64(2), DateTimeKind.Local)));
        return list;
    }
}
