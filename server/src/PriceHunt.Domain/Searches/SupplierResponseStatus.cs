namespace PriceHunt.Domain.Searches;

public enum SupplierResponseStatus
{
    /// <summary>The supplier returned a price.</summary>
    Succeeded = 0,

    /// <summary>The supplier answered with an error.</summary>
    Failed = 1,

    /// <summary>The supplier did not answer before the search deadline.</summary>
    TimedOut = 2,
}
