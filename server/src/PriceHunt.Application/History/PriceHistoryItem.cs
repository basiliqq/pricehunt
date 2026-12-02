using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.History;

/// <summary>One row of the price history: a supplier response together with the route of its search.</summary>
public sealed record PriceHistoryItem(
    long Id,
    Guid SearchId,
    DateTimeOffset RespondedAt,
    string FromLocation,
    string ToLocation,
    string SupplierId,
    string SupplierName,
    SupplierResponseStatus Status,
    decimal? Price,
    int ResponseTimeMs);
