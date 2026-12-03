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
/// A request for one page of the price history. Everything is optional: a query with nothing set asks for the
/// first page of everything, newest first. <see cref="PriceHistoryService"/> checks the values before the query runs.
/// </summary>
public sealed record PriceHistoryQuery
{
    public const int DefaultPageSize = 20;

    /// <summary>Start of the period, inclusive. <c>null</c> leaves it open.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>End of the period, exclusive. <c>null</c> leaves it open.</summary>
    public DateTimeOffset? Until { get; init; }

    /// <summary>One, several or all suppliers. Empty means all.</summary>
    public IReadOnlyCollection<string> SupplierIds { get; init; } = [];

    /// <summary>Text the origin has to contain. <c>null</c> means any origin.</summary>
    public string? FromLocation { get; init; }

    /// <summary>Text the destination has to contain. <c>null</c> means any destination.</summary>
    public string? ToLocation { get; init; }

    /// <summary>Empty means every outcome.</summary>
    public IReadOnlyCollection<SupplierResponseStatus> Statuses { get; init; } = [];

    /// <summary>1-based.</summary>
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = DefaultPageSize;

    public HistorySortField SortBy { get; init; } = HistorySortField.Date;

    public SortDirection SortDirection { get; init; } = SortDirection.Desc;
}
