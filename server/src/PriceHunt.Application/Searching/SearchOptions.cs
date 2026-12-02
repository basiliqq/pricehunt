namespace PriceHunt.Application.Searching;

public sealed class SearchOptions
{
    public const string SectionName = "Search";

    /// <summary>
    /// Hard limit for a whole search. When it elapses, the search ends with whatever has been collected so far.
    /// </summary>
    public TimeSpan MaxDuration { get; set; } = TimeSpan.FromSeconds(6);
}
