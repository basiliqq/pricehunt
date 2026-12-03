using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.History;

/// <summary>
/// One row of the price history: a supplier response together with the route of its search.
/// <c>GET /api/history</c> returns these rows as they are, so the properties are also the fields of its JSON.
/// </summary>
/// <param name="Date">When the supplier answered, or when the search stopped waiting for it.</param>
public sealed record PriceHistoryItem(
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
