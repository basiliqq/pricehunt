namespace PriceHunt.Application.Abstractions;

/// <summary>What is sent to a supplier: the route and the shipping window.</summary>
public sealed record QuoteRequest(string FromLocation, string ToLocation, DateOnly FromDate, DateOnly ToDate);
