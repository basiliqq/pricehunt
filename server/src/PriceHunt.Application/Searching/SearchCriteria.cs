namespace PriceHunt.Application.Searching;

/// <summary>
/// What the user asked for, exactly as it arrived: the hub reads it straight from the client's JSON.
/// Nothing here is trusted yet, and everything may be missing. <see cref="SearchPlanner"/> validates it.
/// </summary>
public sealed record SearchCriteria
{
    public string? FromLocation { get; init; }

    public string? ToLocation { get; init; }

    public DateOnly? FromDate { get; init; }

    public DateOnly? ToDate { get; init; }

    /// <summary><c>null</c> means "all suppliers", which is the default.</summary>
    public IReadOnlyCollection<string>? SupplierIds { get; init; }
}
