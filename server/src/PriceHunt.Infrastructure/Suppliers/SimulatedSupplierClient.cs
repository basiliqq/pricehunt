using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Suppliers;

namespace PriceHunt.Infrastructure.Suppliers;

/// <summary>
/// Stands in for a real supplier integration: it answers after a random delay with a random price,
/// fails at its configured rate, or never answers at all. No network is involved.
/// </summary>
/// <remarks>
/// One parameterised class instead of seven near-identical ones. A real integration would be its own adapter
/// implementing <see cref="ISupplierClient"/> and would be registered next to these.
/// </remarks>
internal sealed class SimulatedSupplierClient(
    SimulatedSupplierProfile profile,
    SupplierSimulationOptions options,
    TimeProvider timeProvider,
    Random random) : ISupplierClient
{
    public Supplier Supplier { get; } = new(profile.Id, profile.Name);

    public async Task<SupplierQuote> GetQuoteAsync(QuoteRequest request, CancellationToken cancellationToken)
    {
        if (profile.NeverResponds)
        {
            // Never completes on its own: only cancellation gets the caller out of here.
            await Task.Delay(Timeout.InfiniteTimeSpan, timeProvider, cancellationToken);
        }

        await Task.Delay(NextDelay(), timeProvider, cancellationToken);

        if (random.NextDouble() < profile.FailureRate)
        {
            throw new SupplierException($"{Supplier.Name} is temporarily unavailable.");
        }

        return new SupplierQuote(NextPrice());
    }

    private TimeSpan NextDelay() =>
        options.MinDelay + ((options.MaxDelay - options.MinDelay) * random.NextDouble());

    private decimal NextPrice() =>
        decimal.Round(options.MinPrice + ((options.MaxPrice - options.MinPrice) * (decimal)random.NextDouble()), 2);
}
