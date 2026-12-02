using PriceHunt.Domain.Searches;
using PriceHunt.Domain.Suppliers;

namespace PriceHunt.Application.Searching;

/// <summary>
/// Something that happened during a search. A search is a stream of these:
/// <see cref="SearchStarted"/>, then one <see cref="QuoteReceived"/> or <see cref="SupplierFailed"/> per supplier
/// that answers, then <see cref="SearchEnded"/>.
/// </summary>
public abstract record SearchEvent(Guid SearchId);

/// <summary>The search is running. Tells the client its id, who is being asked and how long it can take.</summary>
public sealed record SearchStarted(
    Guid SearchId,
    DateTimeOffset StartedAt,
    TimeSpan MaxDuration,
    IReadOnlyList<Supplier> Suppliers) : SearchEvent(SearchId);

/// <summary>A supplier returned a price.</summary>
public sealed record QuoteReceived(
    Guid SearchId,
    Supplier Supplier,
    decimal Price,
    TimeSpan ResponseTime) : SearchEvent(SearchId);

/// <summary>A supplier answered with an error. Other suppliers are not affected.</summary>
public sealed record SupplierFailed(
    Guid SearchId,
    Supplier Supplier,
    string Reason,
    TimeSpan ResponseTime) : SearchEvent(SearchId);

/// <summary>
/// The search is over: either everyone answered (<see cref="SearchStatus.Completed"/>) or the deadline passed
/// (<see cref="SearchStatus.TimedOut"/>). Always the last event of the stream.
/// </summary>
public sealed record SearchEnded(
    Guid SearchId,
    SearchStatus Status,
    int RespondedCount,
    int SupplierCount,
    TimeSpan Duration) : SearchEvent(SearchId);
