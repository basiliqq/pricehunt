using PriceHunt.Domain.Searches;

namespace PriceHunt.Api.Contracts;

/// <summary>Query string of <c>GET /api/history</c>. Every parameter is optional.</summary>
/// <remarks>
/// Enum-like parameters are plain strings here and are parsed by the mapper: minimal-API binding of enums is
/// case-sensitive, while this API uses the same camelCase names in the query string as in its JSON.
/// The two instants are parsed by the mapper as well, so that a value without an offset means UTC
/// and never the time zone the server happens to run in.
/// </remarks>
internal sealed record HistoryRequest
{
    /// <summary>
    /// Start of the period, inclusive: an ISO 8601 date-time such as <c>2026-12-01T00:00:00Z</c>.
    /// A value without an offset is read as UTC.
    /// </summary>
    public string? From { get; init; }

    /// <summary>End of the period, exclusive, in the same format as <see cref="From"/>.</summary>
    public string? Until { get; init; }

    /// <summary>Repeat the parameter to pass several suppliers. Omit it for all suppliers.</summary>
    public string[]? SupplierIds { get; init; }

    /// <summary>"Contains" match on the origin, ignoring the case of the letters A to Z.</summary>
    public string? FromLocation { get; init; }

    /// <summary>"Contains" match on the destination, ignoring the case of the letters A to Z.</summary>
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
