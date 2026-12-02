namespace PriceHunt.Domain.Searches;

public enum SearchStatus
{
    /// <summary>Suppliers are still being queried. Never stored: a search is persisted once it has finished.</summary>
    InProgress = 0,

    /// <summary>Every selected supplier answered, successfully or not, before the deadline.</summary>
    Completed = 1,

    /// <summary>The deadline passed while at least one supplier had not answered.</summary>
    TimedOut = 2,

    /// <summary>The client went away: it disconnected, closed the stream or started a new search.</summary>
    Cancelled = 3,
}
