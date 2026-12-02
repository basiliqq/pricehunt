namespace PriceHunt.Application.Abstractions;

/// <summary>A supplier's answer. Prices are in a single currency (USD) throughout the system.</summary>
public readonly record struct SupplierQuote(decimal Price);
