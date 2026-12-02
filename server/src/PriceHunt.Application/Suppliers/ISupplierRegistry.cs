using System.Diagnostics.CodeAnalysis;
using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Suppliers;

namespace PriceHunt.Application.Suppliers;

/// <summary>The catalogue of suppliers that can be queried.</summary>
public interface ISupplierRegistry
{
    /// <summary>All suppliers, in a stable order.</summary>
    IReadOnlyList<Supplier> Suppliers { get; }

    /// <summary>The adapters behind <see cref="Suppliers"/>, in the same order.</summary>
    IReadOnlyList<ISupplierClient> Clients { get; }

    bool TryGetClient(string supplierId, [NotNullWhen(true)] out ISupplierClient? client);
}
