using PriceHunt.Domain.Suppliers;

namespace PriceHunt.Application.Abstractions;

/// <summary>
/// Port to a single price supplier. Every integration, simulated or real, is an adapter behind this contract,
/// so the search pipeline never depends on how a particular supplier is reached.
/// </summary>
public interface ISupplierClient
{
    Supplier Supplier { get; }

    /// <summary>
    /// Asks the supplier for a price.
    /// </summary>
    /// <remarks>
    /// Implementations must be asynchronous end to end, honour <paramref name="cancellationToken"/>
    /// and report business failures with <see cref="SupplierException"/>.
    /// </remarks>
    Task<SupplierQuote> GetQuoteAsync(QuoteRequest request, CancellationToken cancellationToken);
}
