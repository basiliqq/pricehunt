namespace PriceHunt.Domain.Suppliers;

/// <summary>
/// A price supplier the system can query.
/// </summary>
/// <param name="Id">Stable key used in requests, filters and storage.</param>
/// <param name="Name">Display name.</param>
public sealed record Supplier(string Id, string Name);
