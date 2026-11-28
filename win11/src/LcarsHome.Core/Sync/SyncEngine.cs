using LcarsHome.Core.HomeAssistant;

namespace LcarsHome.Core.Sync;

/// <summary>
/// One kind of data to keep in step between the local database and Home Assistant
/// (a notes list, a shopping list, the agenda).
/// </summary>
public abstract class SyncAdapter<TLocal, TRemote>
    where TLocal : class
    where TRemote : class
{
    /// <summary>Identifies the links of this adapter; includes the remote entity so recoupling starts over.</summary>
    public abstract string Kind { get; }

    public abstract List<TLocal> LoadLocal();
    public abstract TLocal? ReloadLocal(string key);
    public abstract string LocalKey(TLocal l);
    public abstract string LocalFp(TLocal l);

    public abstract Task<List<TRemote>> LoadRemoteAsync(CancellationToken ct);
    public abstract string RemoteId(TRemote r);
    public abstract string RemoteFp(TRemote r);

    /// <summary>Used on the first sync to couple items that already exist on both sides instead of copying them.</summary>
    public abstract string LocalMatchKey(TLocal l);
    public abstract string RemoteMatchKey(TRemote r);

    /// <summary>
    /// False for local items outside what <see cref="LoadRemoteAsync"/> fetches (agenda items outside
    /// the time window): their remote item missing doesn't mean it was deleted.
    /// </summary>
    public virtual bool InRemoteScope(TLocal l) => true;

    /// <summary>False for local items that can't exist remotely yet (an empty note).</summary>
    public virtual bool CanCreateRemote(TLocal l) => true;

    /// <summary>Creates the remote item and returns it as Home Assistant now has it (with its id).</summary>
    public abstract Task<TRemote?> CreateRemoteAsync(TLocal l, ISet<string> knownRemoteIds, CancellationToken ct);
    /// <summary>Changes the remote item to match the local one; returns it as it now is. Null skips this round.</summary>
    public abstract Task<TRemote?> UpdateRemoteAsync(TLocal l, TRemote r, ISet<string> knownRemoteIds, CancellationToken ct);
    public abstract Task DeleteRemoteAsync(TRemote r, CancellationToken ct);

    /// <summary>Stores a remote item locally; null when it can't be (e.g. a duplicate name).</summary>
    public abstract TLocal? CreateLocal(TRemote r);
    /// <summary>Overwrites the local item with the remote one and returns it (its key may change).</summary>
    public abstract TLocal UpdateLocal(TLocal l, TRemote r);
    public abstract void DeleteLocal(TLocal l);
}

public sealed class SyncResult
{
    public int LocalChanges { get; set; }
    public int RemoteChanges { get; set; }
    public List<string> Errors { get; } = [];
    public override string ToString() => $"{LocalChanges} local, {RemoteChanges} remote changes, {Errors.Count} errors";
}

/// <summary>
/// Three-way sync: each side is compared with how it looked after the last sync, so a change on
/// either side is carried to the other; when both changed, Home Assistant wins.
///
/// Meant to run on the UI thread with async/await: local reads and writes happen between awaits,
/// and each local write first checks the item wasn't edited meanwhile (otherwise it waits for the
/// next round).
/// </summary>
public sealed class SyncEngine(LinkStore links)
{
    /// <summary>Safety valve: a round that wants to delete more remote items than this deletes none.</summary>
    public int MaxRemoteDeletes { get; set; } = 10;

    public async Task SyncAsync<TLocal, TRemote>(SyncAdapter<TLocal, TRemote> a, SyncResult result, CancellationToken ct = default)
        where TLocal : class
        where TRemote : class
    {
        var kind = a.Kind;
        var remoteList = await a.LoadRemoteAsync(ct);
        var remote = new Dictionary<string, TRemote>();
        foreach (var r in remoteList)
            remote.TryAdd(a.RemoteId(r), r);
        var knownRemote = new HashSet<string>(remote.Keys);

        var linkMap = links.Load(kind);
        var local = new Dictionary<string, TLocal>();
        foreach (var l in a.LoadLocal())
            local.TryAdd(a.LocalKey(l), l);

        // First couple unlinked items that exist on both sides (same name/text/time).
        var linkedRemote = new HashSet<string>(linkMap.Values.Select(x => x.RemoteId));
        var unlinkedRemote = remote.Values.Where(r => !linkedRemote.Contains(a.RemoteId(r)))
            .GroupBy(a.RemoteMatchKey).ToDictionary(g => g.Key, g => new Queue<TRemote>(g));
        foreach (var l in local.Values.Where(l => !linkMap.ContainsKey(a.LocalKey(l))))
        {
            if (unlinkedRemote.TryGetValue(a.LocalMatchKey(l), out var q) && q.Count > 0)
            {
                var r = q.Dequeue();
                // Remote fingerprint left empty: the remote side counts as changed, so it is applied locally.
                var link = new SyncLink(a.LocalKey(l), a.RemoteId(r), a.LocalFp(l), "");
                linkMap[link.LocalKey] = link;
                linkedRemote.Add(link.RemoteId);
            }
        }

        // Remote deletions this round, held back if there are too many.
        var pendingDeletes = new List<(SyncLink link, TRemote r)>();

        foreach (var link in linkMap.Values.ToList())
        {
            local.TryGetValue(link.LocalKey, out var l);
            remote.TryGetValue(link.RemoteId, out var r);
            var lChanged = l != null && a.LocalFp(l) != link.LocalFp;
            var rChanged = r != null && a.RemoteFp(r) != link.RemoteFp;
            try
            {
                if (l != null && r != null)
                {
                    if (rChanged)
                        ApplyLocal(a, kind, link, l, r, result);
                    else if (lChanged)
                    {
                        TRemote? r2;
                        try
                        {
                            r2 = await a.UpdateRemoteAsync(l, r, knownRemote, ct);
                        }
                        catch (HaException e)
                        {
                            // Couldn't change it there (read-only calendar...): put the remote version back.
                            result.Errors.Add(e.Message);
                            ApplyLocal(a, kind, link, l, r, result);
                            continue;
                        }
                        if (r2 != null)
                        {
                            knownRemote.Add(a.RemoteId(r2));
                            links.Save(kind, new SyncLink(link.LocalKey, a.RemoteId(r2), a.LocalFp(l), a.RemoteFp(r2)));
                            result.RemoteChanges++;
                        }
                    }
                }
                else if (l != null)
                {
                    // Gone in Home Assistant.
                    if (!a.InRemoteScope(l))
                        continue;
                    if (lChanged && a.CanCreateRemote(l))
                    {
                        // Edited here while deleted there: keep the edit.
                        await CreateRemote(a, kind, l, knownRemote, result, ct);
                    }
                    else if (Unchanged(a, l, link.LocalKey, link.LocalFp) is TLocal current)
                    {
                        a.DeleteLocal(current);
                        links.Remove(kind, link.LocalKey);
                        result.LocalChanges++;
                    }
                }
                else if (r != null)
                {
                    // Deleted here.
                    if (rChanged)
                    {
                        links.Remove(kind, link.LocalKey);
                        CreateLocal(a, kind, r, result);
                    }
                    else
                        pendingDeletes.Add((link, r));
                }
                else
                    links.Remove(kind, link.LocalKey);
            }
            catch (HaException e)
            {
                result.Errors.Add(e.Message);
            }
        }

        if (pendingDeletes.Count > MaxRemoteDeletes)
        {
            result.Errors.Add($"{kind}: not deleting {pendingDeletes.Count} items in Home Assistant at once; delete them there if that was meant.");
        }
        else
        {
            foreach (var (link, r) in pendingDeletes)
            {
                try
                {
                    await a.DeleteRemoteAsync(r, ct);
                    links.Remove(kind, link.LocalKey);
                    result.RemoteChanges++;
                }
                catch (HaException e)
                {
                    // Can't delete it there: bring it back here.
                    result.Errors.Add(e.Message);
                    links.Remove(kind, link.LocalKey);
                    CreateLocal(a, kind, r, result);
                }
            }
        }

        // New on one side only.
        var stillLinkedLocal = links.Load(kind);
        linkedRemote = new HashSet<string>(stillLinkedLocal.Values.Select(x => x.RemoteId));
        foreach (var l in local.Values)
        {
            var key = a.LocalKey(l);
            if (stillLinkedLocal.ContainsKey(key) || linkMap.ContainsKey(key) || !a.CanCreateRemote(l) || !a.InRemoteScope(l))
                continue;
            try
            {
                await CreateRemote(a, kind, l, knownRemote, result, ct);
            }
            catch (HaException e)
            {
                result.Errors.Add(e.Message);
            }
        }
        foreach (var r in remote.Values)
        {
            if (linkedRemote.Contains(a.RemoteId(r)) || linkMap.Values.Any(x => x.RemoteId == a.RemoteId(r)))
                continue;
            CreateLocal(a, kind, r, result);
        }
    }

    private static TLocal? Unchanged<TLocal, TRemote>(SyncAdapter<TLocal, TRemote> a, TLocal seen, string key, string? expectedFp)
        where TLocal : class where TRemote : class
    {
        var current = a.ReloadLocal(key);
        if (current == null)
            return null;
        return a.LocalFp(current) == (expectedFp ?? a.LocalFp(seen)) ? current : null;
    }

    private void ApplyLocal<TLocal, TRemote>(SyncAdapter<TLocal, TRemote> a, string kind, SyncLink link, TLocal l, TRemote r, SyncResult result)
        where TLocal : class where TRemote : class
    {
        // Only if nobody edited the item since it was read.
        if (Unchanged(a, l, link.LocalKey, a.LocalFp(l)) is not TLocal current)
            return;
        var l2 = a.UpdateLocal(current, r);
        var key2 = a.LocalKey(l2);
        if (key2 != link.LocalKey)
            links.Remove(kind, link.LocalKey);
        links.Save(kind, new SyncLink(key2, a.RemoteId(r), a.LocalFp(l2), a.RemoteFp(r)));
        if (a.LocalFp(current) != a.LocalFp(l2))
            result.LocalChanges++;
    }

    private void CreateLocal<TLocal, TRemote>(SyncAdapter<TLocal, TRemote> a, string kind, TRemote r, SyncResult result)
        where TLocal : class where TRemote : class
    {
        var l = a.CreateLocal(r);
        if (l == null)
            return;
        links.Save(kind, new SyncLink(a.LocalKey(l), a.RemoteId(r), a.LocalFp(l), a.RemoteFp(r)));
        result.LocalChanges++;
    }

    private async Task CreateRemote<TLocal, TRemote>(SyncAdapter<TLocal, TRemote> a, string kind, TLocal l, ISet<string> knownRemote, SyncResult result, CancellationToken ct)
        where TLocal : class where TRemote : class
    {
        var fp = a.LocalFp(l);
        var r = await a.CreateRemoteAsync(l, knownRemote, ct);
        if (r == null)
            return;
        knownRemote.Add(a.RemoteId(r));
        // Fingerprint as it was sent; if the item was edited meanwhile, the next round pushes that too.
        links.Save(kind, new SyncLink(a.LocalKey(l), a.RemoteId(r), fp, a.RemoteFp(r)));
        result.RemoteChanges++;
    }
}
