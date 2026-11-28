namespace LcarsHome.Gluon;

/// <summary>The parts of the original Tools class that the ported panels use.</summary>
public static class Tools
{
    /// <summary>Day of the week with Monday = 0 and Sunday = 6.</summary>
    public static int DayOfWeekInt(DayOfWeek dw) => dw == DayOfWeek.Sunday ? 6 : (int)dw - 1;

    public static int Bool2Int(bool v) => v ? 1 : 0;
    public static bool Int2Bool(int v) => v != 0;
    public static int Clamp(int value, int min, int max) => Math.Min(Math.Max(value, min), max);

    /// <summary>Tabs and line breaks become spaces, and runs of spaces become one.</summary>
    public static string StripExcessiveWhitespace(string str) =>
        System.Text.RegularExpressions.Regex.Replace(str.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' '), " {2,}", " ");
}

public sealed class AgendaItemSorter : IComparer<AgendaItem>
{
    public int Compare(AgendaItem x, AgendaItem y) => x.startdate.CompareTo(y.startdate);
}

public sealed class GroceriesItemSorter : IComparer<GroceriesItem>
{
    public int Compare(GroceriesItem x, GroceriesItem y) => string.Compare(x.name, y.name, StringComparison.CurrentCulture);
}
