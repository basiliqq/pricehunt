namespace PriceHunt.Api.Contracts;

/// <summary>Argument of the <c>Search</c> hub method.</summary>
internal sealed record SearchRequest
{
    public string? FromLocation { get; init; }

    public string? ToLocation { get; init; }

    public DateOnly? FromDate { get; init; }

    public DateOnly? ToDate { get; init; }

    /// <summary>Suppliers to query. Omit to query all of them.</summary>
    public IReadOnlyList<string>? SupplierIds { get; init; }
}
