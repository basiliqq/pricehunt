namespace PriceHunt.Infrastructure.Suppliers;

/// <summary>
/// Describes the simulated suppliers. They live in configuration, so behaviour can be tuned
/// (or an eighth supplier added) without touching code.
/// </summary>
internal sealed class SupplierSimulationOptions
{
    public const string SectionName = "SupplierSimulation";

    public TimeSpan MinDelay { get; init; } = TimeSpan.FromMilliseconds(500);

    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(5);

    public decimal MinPrice { get; init; } = 800m;

    public decimal MaxPrice { get; init; } = 4000m;

    public IReadOnlyList<SimulatedSupplierProfile> Suppliers { get; init; } = [];

    /// <summary>Returns everything that is wrong with the configuration; empty when it is usable.</summary>
    public IEnumerable<string> Validate()
    {
        if (MinDelay < TimeSpan.Zero || MaxDelay < MinDelay)
        {
            yield return "MinDelay must not be negative and MaxDelay must not be shorter than MinDelay.";
        }

        if (MinPrice <= 0 || MaxPrice < MinPrice)
        {
            yield return "MinPrice must be positive and MaxPrice must not be lower than MinPrice.";
        }

        if (Suppliers.Count == 0)
        {
            yield return "At least one supplier must be configured.";
        }

        foreach (var supplier in Suppliers)
        {
            if (string.IsNullOrWhiteSpace(supplier.Id) || string.IsNullOrWhiteSpace(supplier.Name))
            {
                yield return "Every supplier needs an Id and a Name.";
            }

            if (supplier.FailureRate is < 0 or > 1)
            {
                yield return $"FailureRate of supplier '{supplier.Id}' must be between 0 and 1.";
            }
        }

        // The id is what a search and the history refer to a supplier by, so it has to name exactly one.
        var repeatedIds = Suppliers
            .Where(supplier => !string.IsNullOrWhiteSpace(supplier.Id))
            .GroupBy(supplier => supplier.Id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1);

        foreach (var repeated in repeatedIds)
        {
            yield return $"Supplier id '{repeated.Key}' is configured more than once.";
        }
    }
}

internal sealed class SimulatedSupplierProfile
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>Probability, from 0 to 1, that a call ends with an error instead of a price.</summary>
    public double FailureRate { get; init; }

    /// <summary>The supplier accepts the call and then stays silent forever.</summary>
    public bool NeverResponds { get; init; }
}
