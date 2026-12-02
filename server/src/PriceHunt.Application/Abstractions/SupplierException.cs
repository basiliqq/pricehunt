namespace PriceHunt.Application.Abstractions;

/// <summary>
/// A failure a supplier adapter reports on purpose. Its message is safe to show to the user;
/// any other exception coming out of an adapter is treated as unexpected and is not exposed.
/// </summary>
public sealed class SupplierException : Exception
{
    public SupplierException()
    {
    }

    public SupplierException(string message)
        : base(message)
    {
    }

    public SupplierException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
