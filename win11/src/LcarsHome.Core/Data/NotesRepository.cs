using LcarsHome.Core.Models;

namespace LcarsHome.Core.Data;

public sealed class NotesRepository(LcarsDatabase db)
{
    public List<Note> GetAll()
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, text, updated_ticks FROM notes ORDER BY id;";
        using var r = cmd.ExecuteReader();
        var list = new List<Note>();
        while (r.Read())
            list.Add(new Note { Id = r.GetInt64(0), Text = r.GetString(1), Updated = new DateTime(r.GetInt64(2), DateTimeKind.Local) });
        return list;
    }

    public void Save(Note note)
    {
        note.Updated = DateTime.Now;
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        if (note.Id == 0)
            cmd.CommandText = "INSERT INTO notes (text, updated_ticks) VALUES ($t, $u); SELECT last_insert_rowid();";
        else
        {
            cmd.CommandText = "UPDATE notes SET text = $t, updated_ticks = $u WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", note.Id);
        }
        cmd.Parameters.AddWithValue("$t", note.Text);
        cmd.Parameters.AddWithValue("$u", note.Updated.Ticks);
        if (note.Id == 0)
            note.Id = Convert.ToInt64(cmd.ExecuteScalar());
        else
            cmd.ExecuteNonQuery();
    }

    /// <summary>Swaps the text of two notes, which is how the original moved notes up and down.</summary>
    public void Swap(Note first, Note second)
    {
        using var c = db.Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE notes SET text = $t2 WHERE id = $id1;
            UPDATE notes SET text = $t1 WHERE id = $id2;
            """;
        cmd.Parameters.AddWithValue("$t1", first.Text);
        cmd.Parameters.AddWithValue("$t2", second.Text);
        cmd.Parameters.AddWithValue("$id1", first.Id);
        cmd.Parameters.AddWithValue("$id2", second.Id);
        cmd.ExecuteNonQuery();
        tx.Commit();
        (first.Text, second.Text) = (second.Text, first.Text);
    }

    /// <summary>Removes notes without text. Returns true when any were removed.</summary>
    public bool DeleteEmptyNotes()
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM notes WHERE trim(text) = '';";
        return cmd.ExecuteNonQuery() > 0;
    }

    public void Delete(long id)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM notes WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }
}
