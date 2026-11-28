using LcarsHome.Core.Models;

namespace LcarsHome.Core.Data;

public sealed class NotesRepository(LcarsDatabase db)
{
    public List<Note> GetAll()
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, text, updated_ticks FROM notes ORDER BY updated_ticks DESC, id DESC;";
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

    public void Delete(long id)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM notes WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }
}
