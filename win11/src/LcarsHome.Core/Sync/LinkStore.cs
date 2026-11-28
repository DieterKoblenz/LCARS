using LcarsHome.Core.Data;

namespace LcarsHome.Core.Sync;

/// <summary>A local row coupled to a remote item, with both fingerprints as they were after the last sync.</summary>
public sealed record SyncLink(string LocalKey, string RemoteId, string LocalFp, string RemoteFp);

public sealed class LinkStore(LcarsDatabase db)
{
    public Dictionary<string, SyncLink> Load(string kind)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT local_key, remote_id, local_fp, remote_fp FROM ha_links WHERE kind = $k;";
        cmd.Parameters.AddWithValue("$k", kind);
        using var r = cmd.ExecuteReader();
        var d = new Dictionary<string, SyncLink>();
        while (r.Read())
            d[r.GetString(0)] = new SyncLink(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3));
        return d;
    }

    public void Save(string kind, SyncLink link)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO ha_links (kind, local_key, remote_id, local_fp, remote_fp) VALUES ($k, $l, $r, $lf, $rf)
                ON CONFLICT(kind, local_key) DO UPDATE SET remote_id = $r, local_fp = $lf, remote_fp = $rf;
            """;
        cmd.Parameters.AddWithValue("$k", kind);
        cmd.Parameters.AddWithValue("$l", link.LocalKey);
        cmd.Parameters.AddWithValue("$r", link.RemoteId);
        cmd.Parameters.AddWithValue("$lf", link.LocalFp);
        cmd.Parameters.AddWithValue("$rf", link.RemoteFp);
        cmd.ExecuteNonQuery();
    }

    public void Remove(string kind, string localKey)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM ha_links WHERE kind = $k AND local_key = $l;";
        cmd.Parameters.AddWithValue("$k", kind);
        cmd.Parameters.AddWithValue("$l", localKey);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Forgets every link of a kind (e.g. when a list is coupled to another entity).</summary>
    public void Clear(string kind)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM ha_links WHERE kind = $k;";
        cmd.Parameters.AddWithValue("$k", kind);
        cmd.ExecuteNonQuery();
    }
}
