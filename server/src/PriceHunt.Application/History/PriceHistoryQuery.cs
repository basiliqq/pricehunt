using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.History;

public enum HistorySortField
{
    Date,
    Route,
    Supplier,
    Price,
    ResponseTime,
    Status,
}

public enum SortDirection
{
    Asc,
    Desc,
}

/// <summary>
/// A history request exactly as it arrived. Everything is optional; <see cref="PriceHistoryService"/> validates it
/// and fills in the defaults.
/// </summary>
public sealed record PriceHistoryQuery
{
    /// <summary>Start of the period, inclusive. <c>null</c> leaves it open.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>End of the period, exclusive. <c>null</c> leaves it open.</summary>
    public DateTimeOffset? Until { get; init; }

    /// <summary>One, several or all suppliers. <c>null</c> or empty means all.</summary>
    public IReadOnlyCollection<string>? SupplierIds { get; init; }

    public string? FromLocation { get; init; }

    public string? ToLocation { get; init; }

    /// <summary><c>null</c> or empty means every outcome.</summary>
    public IReadOnlyCollection<SupplierResponseStatus>? Statuses { get; init; }

    public int? Page { get; init; }

    public int? PageSize { get; init; }

    public HistorySortField? SortBy { get; init; }

    public SortDirection? SortDirection { get; init; }
}
