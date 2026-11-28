using LcarsHome.Core.Agenda;
using LcarsHome.Core.Models;
using Microsoft.Data.Sqlite;

namespace LcarsHome.Core.Data;

public sealed class AgendaRepository(LcarsDatabase db)
{
    public List<AgendaItem> GetAll()
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, description, start_ticks, duration_ticks, recurrence, alarm_minutes, color, count_years FROM agenda ORDER BY start_ticks;";
        using var r = cmd.ExecuteReader();
        var list = new List<AgendaItem>();
        while (r.Read())
            list.Add(Read(r));
        return list;
    }

    /// <summary>Occurrences overlapping [from, to), with recurring items expanded.</summary>
    public List<AgendaOccurrence> GetOccurrences(DateTime from, DateTime to)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        // Recurring items can start long before the range, so always load them.
        cmd.CommandText = """
            SELECT id, description, start_ticks, duration_ticks, recurrence, alarm_minutes, color, count_years FROM agenda
            WHERE start_ticks < $to AND (recurrence <> 0 OR start_ticks + duration_ticks >= $from);
            """;
        cmd.Parameters.AddWithValue("$from", from.Ticks);
        cmd.Parameters.AddWithValue("$to", to.Ticks);
        using var r = cmd.ExecuteReader();
        var items = new List<AgendaItem>();
        while (r.Read())
            items.Add(Read(r));
        return RecurrenceExpander.ExpandAll(items, from, to);
    }

    public void Save(AgendaItem item)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        if (item.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO agenda (description, start_ticks, duration_ticks, recurrence, alarm_minutes, color, count_years)
                VALUES ($d, $s, $du, $r, $a, $c, $y);
                SELECT last_insert_rowid();
                """;
        }
        else
        {
            cmd.CommandText = """
                UPDATE agenda SET description = $d, start_ticks = $s, duration_ticks = $du,
                    recurrence = $r, alarm_minutes = $a, color = $c, count_years = $y
                WHERE id = $id;
                """;
            cmd.Parameters.AddWithValue("$id", item.Id);
        }
        cmd.Parameters.AddWithValue("$d", item.Description);
        cmd.Parameters.AddWithValue("$s", item.Start.Ticks);
        cmd.Parameters.AddWithValue("$du", item.Duration.Ticks);
        cmd.Parameters.AddWithValue("$r", (int)item.Recurrence);
        cmd.Parameters.AddWithValue("$a", (object?)item.AlarmMinutesBefore ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$c", item.ColorIndex);
        cmd.Parameters.AddWithValue("$y", item.CountYears ? 1 : 0);

        if (item.Id == 0)
            item.Id = Convert.ToInt64(cmd.ExecuteScalar());
        else
            cmd.ExecuteNonQuery();
    }

    public AgendaItem? Get(long id) => GetAll().FirstOrDefault(i => i.Id == id);

    public void Delete(long id)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM agenda WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    private static AgendaItem Read(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        Description = r.GetString(1),
        Start = new DateTime(r.GetInt64(2), DateTimeKind.Local),
        Duration = TimeSpan.FromTicks(r.GetInt64(3)),
        Recurrence = (Recurrence)r.GetInt32(4),
        AlarmMinutesBefore = r.IsDBNull(5) ? null : r.GetInt32(5),
        ColorIndex = r.GetInt32(6),
        CountYears = r.GetInt32(7) != 0,
    };
}
