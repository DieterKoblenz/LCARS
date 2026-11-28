using System.IO;

namespace LcarsHome.Gluon;

// Ported from Multimedia/DirectoryEntry.cs
public struct DirectoryEntry
{
    // Example for full name:       C:\WADs\Foo\Bar.WAD
    public bool isdirectory;
    public string filename;         // Bar.WAD
    public string filetitle;        // Bar
    public string extension;        // .WAD
    public string path;             // C:\WADs\Foo
    public string filepathname;     // C:\WADs\Foo\Bar.WAD

    public DirectoryEntry(string fullname)
    {
        isdirectory = !File.Exists(fullname);
        filename = Path.GetFileName(fullname);
        if (isdirectory)
        {
            filetitle = Path.GetFileName(fullname);
            extension = "";
        }
        else
        {
            filetitle = Path.GetFileNameWithoutExtension(fullname);
            extension = Path.GetExtension(fullname);
        }
        path = Path.GetDirectoryName(fullname) ?? "";
        filepathname = Path.Combine(path, filename);
    }
}

// Ported from Multimedia/DirectoryList.cs. Folders that can't be read are skipped instead of failing.
public sealed class DirectoryList
{
    private DirectoryEntry[] directories = [];
    private DirectoryEntry[] files = [];
    private DirectoryEntry[] allentries = [];

    public string Path { get; private set; } = "";
    public int DirectoryCount => directories.Length;
    public int FileCount => files.Length;
    public int TotalCount => allentries.Length;
    public DirectoryEntry this[int index] => allentries[index];

    public DirectoryList(string path, string? filterext, bool subdirectories, string searchpattern = "*")
    {
        Path = System.IO.Path.GetFullPath(path);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = subdirectories,
            IgnoreInaccessible = true,
            MatchCasing = MatchCasing.CaseInsensitive,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };
        string[] dirnames = [], filenames = [];
        try
        {
            dirnames = Directory.GetDirectories(path, searchpattern, options);
            filenames = Directory.GetFiles(path, searchpattern, options);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            GluonApp.WriteLogLine($"Can't read {path}: {e.Message}");
        }
        Array.Sort(dirnames, StringComparer.CurrentCultureIgnoreCase);
        Array.Sort(filenames, StringComparer.CurrentCultureIgnoreCase);
        directories = dirnames.Select(d => new DirectoryEntry(d)).ToArray();
        files = filenames.Select(f => new DirectoryEntry(f))
            .Where(e => filterext == null || (e.extension.Length > 0 && filterext.Contains(e.extension.ToLowerInvariant())))
            .ToArray();
        UpdateAllItemsList();
    }

    private DirectoryList(DirectoryList a, DirectoryList b)
    {
        directories = a.directories.Concat(b.directories).ToArray();
        files = a.files.Concat(b.files).ToArray();
        UpdateAllItemsList();
    }

    private void UpdateAllItemsList() => allentries = directories.Concat(files).ToArray();

    public static DirectoryList operator +(DirectoryList a, DirectoryList b) => new(a, b);
}
