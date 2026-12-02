using PriceHunt.Domain.Suppliers;

namespace PriceHunt.Domain.Searches;

/// <summary>
/// What one supplier answered, or failed to answer, within a single <see cref="Search"/>.
/// Created only through the aggregate, so a response can never exist without its search.
/// </summary>
public sealed class SupplierResponse
{
    public const int MaxErrorLength = 500;

    /// <summary>Prices are money: two decimal places.</summary>
    public const int PriceScale = 2;

    // The parameter names match the property names so that EF Core can use this constructor when reading rows.
    private SupplierResponse(
        Guid searchId,
        string supplierId,
        string supplierName,
        SupplierResponseStatus status,
        decimal? price,
        int responseTimeMs,
        DateTimeOffset respondedAt,
        string? error)
    {
        SearchId = searchId;
        SupplierId = supplierId;
        SupplierName = supplierName;
        Status = status;
        Price = price;
        ResponseTimeMs = responseTimeMs;
        RespondedAt = respondedAt;
        Error = error;
    }

    public long Id { get; private set; }

    public Guid SearchId { get; private set; }

    public string SupplierId { get; private set; }

    /// <summary>Snapshot of the supplier name at the time of the search; history rows are immutable facts.</summary>
    public string SupplierName { get; private set; }

    public SupplierResponseStatus Status { get; private set; }

    /// <summary>Set if and only if <see cref="Status"/> is <see cref="SupplierResponseStatus.Succeeded"/>.</summary>
    public decimal? Price { get; private set; }

    /// <summary>Time from the start of the call until the outcome was known.</summary>
    public int ResponseTimeMs { get; private set; }

    public DateTimeOffset RespondedAt { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Rounds an amount to the precision prices are recorded with.</summary>
    public static decimal RoundPrice(decimal amount) => Math.Round(amount, PriceScale, MidpointRounding.AwayFromZero);

    internal static SupplierResponse Succeeded(Guid searchId, Supplier supplier, decimal price, TimeSpan responseTime, DateTimeOffset respondedAt) =>
        new(searchId, supplier.Id, supplier.Name, SupplierResponseStatus.Succeeded,
            RoundPrice(price), ToMilliseconds(responseTime), respondedAt, error: null);

    internal static SupplierResponse Failed(Guid searchId, Supplier supplier, string error, TimeSpan responseTime, DateTimeOffset respondedAt) =>
        new(searchId, supplier.Id, supplier.Name, SupplierResponseStatus.Failed,
            price: null, ToMilliseconds(responseTime), respondedAt, Truncate(error));

    internal static SupplierResponse TimedOut(Guid searchId, Supplier supplier, TimeSpan waited, DateTimeOffset respondedAt) =>
        new(searchId, supplier.Id, supplier.Name, SupplierResponseStatus.TimedOut,
            price: null, ToMilliseconds(waited), respondedAt, error: null);

    private static int ToMilliseconds(TimeSpan duration) => (int)Math.Round(duration.TotalMilliseconds);

    private static string Truncate(string error) => error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
}
