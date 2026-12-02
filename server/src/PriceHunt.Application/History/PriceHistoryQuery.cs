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
    /// <summary>First calendar day to include, in <see cref="TimeZone"/>.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>Last calendar day to include (the whole day), in <see cref="TimeZone"/>.</summary>
    public DateOnly? EndDate { get; init; }

    /// <summary>IANA time zone the dates are expressed in, for example <c>Europe/Kyiv</c>. Defaults to UTC.</summary>
    public string? TimeZone { get; init; }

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
