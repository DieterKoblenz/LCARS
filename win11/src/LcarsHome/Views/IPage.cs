namespace LcarsHome.Views;

/// <summary>A page shown in the main content area.</summary>
public interface IPage
{
    string Title { get; }

    /// <summary>Called each time the page is navigated to.</summary>
    void Refresh();
}
