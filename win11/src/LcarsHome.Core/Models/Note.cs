namespace LcarsHome.Core.Models;

public sealed class Note
{
    public long Id { get; set; }
    public string Text { get; set; } = "";
    public DateTime Updated { get; set; }

    public string Title
    {
        get
        {
            var first = Text.Split('\n', 2)[0].Trim();
            return first.Length == 0 ? "(empty note)" : first;
        }
    }
}
