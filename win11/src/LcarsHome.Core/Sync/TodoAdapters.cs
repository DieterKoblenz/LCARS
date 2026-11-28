using System.Text.RegularExpressions;
using LcarsHome.Core.Data;
using LcarsHome.Core.HomeAssistant;
using LcarsHome.Core.Models;

namespace LcarsHome.Core.Sync;

/// <summary>Notes on a Home Assistant to-do list: the first line is the item, the rest its description.</summary>
public sealed class NotesAdapter(IHaClient ha, NotesRepository repo, string entityId) : SyncAdapter<Note, HaTodoItem>
{
    private HaFeatures? features;

    public override string Kind => "notes:" + entityId;

    public static string Normalize(string text) =>
        string.Join("\n", text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => l.TrimEnd())).Trim();

    public static (string summary, string description) Split(string text)
    {
        var t = Normalize(text);
        var i = t.IndexOf('\n');
        return i < 0 ? (t, "") : (t[..i].Trim(), t[(i + 1)..].Trim());
    }

    public static string Join(HaTodoItem r) =>
        Normalize(string.IsNullOrWhiteSpace(r.Description) ? r.Summary : r.Summary + "\n" + r.Description);

    public override List<Note> LoadLocal() => repo.GetAll();
    public override Note? ReloadLocal(string key) => repo.GetAll().FirstOrDefault(n => n.Id.ToString() == key);
    public override string LocalKey(Note l) => l.Id.ToString();
    public override string LocalFp(Note l) => Normalize(l.Text);
    public override string LocalMatchKey(Note l) => Normalize(l.Text);
    public override bool CanCreateRemote(Note l) => Normalize(l.Text).Length > 0;

    public override async Task<List<HaTodoItem>> LoadRemoteAsync(CancellationToken ct)
    {
        features ??= await ha.GetFeaturesAsync(entityId, ct);
        return (await ha.GetTodoItemsAsync(entityId, ct)).Where(i => i.IsOpen).ToList();
    }

    public override string RemoteId(HaTodoItem r) => r.Uid;
    public override string RemoteFp(HaTodoItem r) => r.Summary + "\u0001" + (r.Description ?? "");
    public override string RemoteMatchKey(HaTodoItem r) => Join(r);

    private (string summary, string? description) ToRemote(Note l)
    {
        var (s, d) = Split(l.Text);
        if (features is HaFeatures f && !f.HasFlag(HaFeatures.SetDescription))
            return (d.Length == 0 ? s : s + " / " + d.Replace("\n", " / "), null);
        return (s, d);
    }

    public override async Task<HaTodoItem?> CreateRemoteAsync(Note l, ISet<string> known, CancellationToken ct)
    {
        var (s, d) = ToRemote(l);
        await ha.AddTodoItemAsync(entityId, s, string.IsNullOrEmpty(d) ? null : d, ct);
        return (await ha.GetTodoItemsAsync(entityId, ct)).LastOrDefault(i => i.IsOpen && i.Summary == s && !known.Contains(i.Uid));
    }

    public override async Task<HaTodoItem?> UpdateRemoteAsync(Note l, HaTodoItem r, ISet<string> known, CancellationToken ct)
    {
        // An emptied note is removed when the notes screen closes; don't send an empty item.
        if (!CanCreateRemote(l))
            return null;
        var (s, d) = ToRemote(l);
        await ha.UpdateTodoItemAsync(entityId, r.Uid, s, d, null, ct);
        return r with { Summary = s, Description = d ?? r.Description };
    }

    public override Task DeleteRemoteAsync(HaTodoItem r, CancellationToken ct) => ha.RemoveTodoItemAsync(entityId, r.Uid, ct);

    public override Note? CreateLocal(HaTodoItem r)
    {
        var n = new Note { Text = Join(r) };
        repo.Save(n);
        return n;
    }

    public override Note UpdateLocal(Note l, HaTodoItem r)
    {
        var text = Join(r);
        if (Normalize(l.Text) != text)
        {
            l.Text = text;
            repo.Save(l);
        }
        return l;
    }

    public override void DeleteLocal(Note l) => repo.Delete(l.Id);
}

/// <summary>
/// One of the three shopping lists on a Home Assistant to-do list. A count above one is written in
/// front of the name ("3x Melk"). Removing an item here checks it off there.
/// </summary>
public sealed partial class GroceriesAdapter(IHaClient ha, GroceriesRepository repo, int list, string entityId) : SyncAdapter<GroceryItem, HaTodoItem>
{
    public override string Kind => $"groceries{list}:{entityId}";

    [GeneratedRegex(@"^\s*(\d+)\s*[x×]\s+(.+?)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex CountPrefix();

    public static (string name, int count) Parse(string summary)
    {
        var m = CountPrefix().Match(summary);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var c) && c > 0)
            return (m.Groups[2].Value, c);
        return (summary.Trim(), 1);
    }

    public static string Format(string name, int count) => count > 1 ? $"{count}x {name}" : name;

    private static string Key(string name) => name.Trim().ToLowerInvariant();

    public override List<GroceryItem> LoadLocal() => repo.GetList(list);
    public override GroceryItem? ReloadLocal(string key) => repo.GetList(list).FirstOrDefault(g => Key(g.Name) == key);
    public override string LocalKey(GroceryItem l) => Key(l.Name);
    public override string LocalFp(GroceryItem l) => l.Name + "\u0001" + l.Count;
    public override string LocalMatchKey(GroceryItem l) => Key(l.Name);

    public override async Task<List<HaTodoItem>> LoadRemoteAsync(CancellationToken ct) =>
        (await ha.GetTodoItemsAsync(entityId, ct)).Where(i => i.IsOpen && Parse(i.Summary).name.Length > 0).ToList();

    public override string RemoteId(HaTodoItem r) => r.Uid;
    public override string RemoteFp(HaTodoItem r) => r.Summary;
    public override string RemoteMatchKey(HaTodoItem r) => Key(Parse(r.Summary).name);

    public override async Task<HaTodoItem?> CreateRemoteAsync(GroceryItem l, ISet<string> known, CancellationToken ct)
    {
        var s = Format(l.Name, l.Count);
        await ha.AddTodoItemAsync(entityId, s, null, ct);
        return (await ha.GetTodoItemsAsync(entityId, ct)).LastOrDefault(i => i.IsOpen && i.Summary == s && !known.Contains(i.Uid));
    }

    public override async Task<HaTodoItem?> UpdateRemoteAsync(GroceryItem l, HaTodoItem r, ISet<string> known, CancellationToken ct)
    {
        var s = Format(l.Name, l.Count);
        await ha.UpdateTodoItemAsync(entityId, r.Uid, s, null, null, ct);
        return r with { Summary = s };
    }

    public override Task DeleteRemoteAsync(HaTodoItem r, CancellationToken ct) =>
        ha.UpdateTodoItemAsync(entityId, r.Uid, null, null, "completed", ct);

    public override GroceryItem? CreateLocal(HaTodoItem r)
    {
        var (name, count) = Parse(r.Summary);
        if (ReloadLocal(Key(name)) != null)
            return null;
        // Counts towards "most used", as if it was added here.
        repo.Set(name, list, count, countUse: true);
        return ReloadLocal(Key(name));
    }

    public override GroceryItem UpdateLocal(GroceryItem l, HaTodoItem r)
    {
        var (name, count) = Parse(r.Summary);
        if (Key(name) != Key(l.Name))
        {
            if (ReloadLocal(Key(name)) != null)
                return l; // renamed onto another item that already exists here
            repo.Delete(l.Name, list);
        }
        if (name != l.Name || count != l.Count)
            repo.Set(name, list, count, countUse: false);
        return ReloadLocal(Key(name)) ?? l;
    }

    public override void DeleteLocal(GroceryItem l) => repo.Delete(l.Name, list);
}
