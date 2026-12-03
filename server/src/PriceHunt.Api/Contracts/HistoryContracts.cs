using Microsoft.AspNetCore.Mvc;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Api.Contracts;

/// <summary>Query string of <c>GET /api/history</c>. Every parameter is optional.</summary>
/// <remarks>
/// Each property states its name in the query string. Binding would find the values without that, but the name
/// is also what the OpenAPI document shows and what a binding error is reported under, and both should read
/// <c>pageSize</c>, like the JSON this API returns, not <c>PageSize</c>.
/// <para>
/// Enum-like parameters are plain strings here and are parsed by the mapper. It accepts exactly the names this
/// API uses in its JSON and answers anything else with the list of allowed values; model binding would also
/// take a number such as <c>status=1</c>. The two instants are parsed by the mapper as well, so that a value
/// without an offset means UTC and never the time zone the server happens to run in.
/// </para>
/// </remarks>
public sealed record HistoryRequest
{
    /// <summary>
    /// Start of the period, inclusive: an ISO 8601 date-time such as <c>2026-12-01T00:00:00Z</c>.
    /// A value without an offset is read as UTC.
    /// </summary>
    [FromQuery(Name = "from")]
    public string? From { get; init; }

    /// <summary>End of the period, exclusive, in the same format as <see cref="From"/>.</summary>
    [FromQuery(Name = "until")]
    public string? Until { get; init; }

    /// <summary>Repeat the parameter to pass several suppliers. Omit it for all suppliers.</summary>
    [FromQuery(Name = "supplierIds")]
    public string[]? SupplierIds { get; init; }

    /// <summary>"Contains" match on the origin, ignoring the case of the letters A to Z.</summary>
    [FromQuery(Name = "fromLocation")]
    public string? FromLocation { get; init; }

    /// <summary>"Contains" match on the destination, ignoring the case of the letters A to Z.</summary>
    [FromQuery(Name = "toLocation")]
    public string? ToLocation { get; init; }

    /// <summary>
    /// Outcomes to include: <c>succeeded</c>, <c>failed</c>, <c>timedOut</c>. Repeat the parameter for several; omit it for all.
    /// </summary>
    [FromQuery(Name = "status")]
    public string[]? Status { get; init; }

    /// <summary>1-based page number, 1 to 100000. Defaults to 1.</summary>
    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    /// <summary>Rows per page, 1 to 100. Defaults to 20.</summary>
    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    /// <summary>
    /// <c>date</c> (default), <c>route</c>, <c>supplier</c>, <c>price</c>, <c>responseTime</c> or <c>status</c>.
    /// </summary>
    [FromQuery(Name = "sortBy")]
    public string? SortBy { get; init; }

    /// <summary><c>asc</c> or <c>desc</c> (default).</summary>
    [FromQuery(Name = "sortDirection")]
    public string? SortDirection { get; init; }
}

public sealed record HistoryItemDto(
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

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
