namespace AnimeFeedManager.Web.Features.Components.SeriesGrid;

public readonly record struct FilterCounters(
    uint Total, 
    uint Available,
    uint Interested,
    uint Subscribed,
    uint Completed, 
    uint NotAvailable);

public static class GridFilterKeys
{
    public const string All = "";
    public const string Available = "available";
    public const string Subscribed = "subscribed";
    public const string Interested = "interested";
    public const string Completed = "completed";
    public const string NotAvailable = "not-available";

    /// <summary>The requested filter if the grid offers it to this viewer; otherwise <see cref="All"/>.</summary>
    public static string Normalize(string? requested, bool isAuthenticated) => requested switch
    {
        Available or Completed or NotAvailable => requested,
        Subscribed or Interested when isAuthenticated => requested,
        _ => All
    };

    /// <summary>Display name of a key, as GridFilter labels its button.</summary>
    public static string Label(string key) => key switch
    {
        Available => "Available",
        Subscribed => "Subscribed",
        Interested => "Interested",
        Completed => "Completed",
        NotAvailable => "Not Available",
        _ => "All"
    };
}
