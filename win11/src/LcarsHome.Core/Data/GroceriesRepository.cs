using LcarsHome.Core.Models;

namespace LcarsHome.Core.Data;

public sealed class GroceriesRepository(LcarsDatabase db)
{
    public List<GroceryItem> GetList()
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT name, count FROM groceries ORDER BY name COLLATE NOCASE;";
        using var r = cmd.ExecuteReader();
        var list = new List<GroceryItem>();
        while (r.Read())
            list.Add(new GroceryItem(r.GetString(0), r.GetInt32(1)));
        return list;
    }

    /// <summary>Adds one of <paramref name="name"/> to the list and remembers it for suggestions.</summary>
    public void Add(string name, DateTime? now = null)
    {
        name = name.Trim();
        if (name.Length == 0)
            return;
        var ticks = (now ?? DateTime.Now).Ticks;

        using var c = db.Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO groceries (name, count) VALUES ($n, 1)
                ON CONFLICT(name) DO UPDATE SET count = count + 1;
            INSERT INTO groceries_history (name, times_used, last_used_ticks) VALUES ($n, 1, $t)
                ON CONFLICT(name) DO UPDATE SET times_used = times_used + 1, last_used_ticks = $t;
            """;
        cmd.Parameters.AddWithValue("$n", name);
        cmd.Parameters.AddWithValue("$t", ticks);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    /// <summary>Removes one of <paramref name="name"/>; the entry disappears when the count reaches zero.</summary>
    public void RemoveOne(string name)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            UPDATE groceries SET count = count - 1 WHERE name = $n;
            DELETE FROM groceries WHERE name = $n AND count <= 0;
            """;
        cmd.Parameters.AddWithValue("$n", name);
        cmd.ExecuteNonQuery();
    }

    public void Clear()
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM groceries;";
        cmd.ExecuteNonQuery();
    }

    public List<GrocerySuggestion> GetSuggestions(int max, bool mostRecent = false)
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
