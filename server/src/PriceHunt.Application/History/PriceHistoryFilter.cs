using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.History;

/// <summary>
/// A validated history request in the terms the data store understands: UTC instants instead of local calendar days,
/// and no optional paging or sorting left to decide.
/// </summary>
/// <param name="From">Inclusive lower bound of the response timestamp.</param>
/// <param name="Until">Exclusive upper bound of the response timestamp.</param>
public sealed record PriceHistoryFilter(
    DateTimeOffset? From,
    DateTimeOffset? Until,
    IReadOnlyCollection<string> SupplierIds,
    string? FromLocation,
    string? ToLocation,
    IReadOnlyCollection<SupplierResponseStatus> Statuses,
    HistorySortField SortBy,
    SortDirection SortDirection,
    int Page,
    int PageSize);
