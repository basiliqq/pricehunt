using PriceHunt.Domain.Searches;

namespace PriceHunt.Api.Contracts;

/// <summary>Query string of <c>GET /api/history</c>. Every parameter is optional.</summary>
/// <remarks>
/// Enum-like parameters are plain strings here and are parsed by the mapper: minimal-API binding of enums is
/// case-sensitive, while this API uses the same camelCase names in the query string as in its JSON.
/// </remarks>
internal sealed record HistoryRequest
{
    /// <summary>First day to include, <c>yyyy-MM-dd</c>.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>Last day to include (the whole day), <c>yyyy-MM-dd</c>.</summary>
    public DateOnly? EndDate { get; init; }

    /// <summary>IANA time zone the two dates are expressed in. Defaults to UTC.</summary>
    public string? TimeZone { get; init; }

    /// <summary>Repeat the parameter to pass several suppliers. Omit it for all suppliers.</summary>
    public string[]? SupplierIds { get; init; }

    /// <summary>Case-insensitive "contains" match on the origin.</summary>
    public string? FromLocation { get; init; }

    /// <summary>Case-insensitive "contains" match on the destination.</summary>
    public string? ToLocation { get; init; }

    /// <summary>
    /// Outcomes to include: <c>succeeded</c>, <c>failed</c>, <c>timedOut</c>. Repeat the parameter for several; omit it for all.
    /// </summary>
    public string[]? Status { get; init; }

    /// <summary>1-based page number. Defaults to 1.</summary>
    public int? Page { get; init; }

    /// <summary>Rows per page, 1 to 100. Defaults to 20.</summary>
    public int? PageSize { get; init; }

    /// <summary>
    /// <c>date</c> (default), <c>route</c>, <c>supplier</c>, <c>price</c>, <c>responseTime</c> or <c>status</c>.
    /// </summary>
    public string? SortBy { get; init; }

    /// <summary><c>asc</c> or <c>desc</c> (default).</summary>
    public string? SortDirection { get; init; }
}

internal sealed record HistoryItemDto(
    long Id,
    Guid SearchId,
    DateTimeOffset Date,
    string FromLocation,
    string ToLocation,
    string SupplierId,
    string SupplierName,
    SupplierResponseStatus Status,
    decimal? Price,
    int ResponseTimeMs);

internal sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
