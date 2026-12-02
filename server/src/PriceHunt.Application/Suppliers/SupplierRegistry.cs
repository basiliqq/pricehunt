using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Suppliers;

namespace PriceHunt.Application.Suppliers;

/// <summary>
/// Built once at startup from every registered <see cref="ISupplierClient"/>. Adding a supplier means registering
/// one more adapter; nothing else in the application changes.
/// </summary>
internal sealed class SupplierRegistry : ISupplierRegistry
{
    private readonly FrozenDictionary<string, ISupplierClient> _clientsById;

    public SupplierRegistry(IEnumerable<ISupplierClient> clients)
    {
        Clients = [.. clients];

        if (Clients.Count == 0)
        {
            throw new InvalidOperationException("At least one supplier must be registered.");
        }

        var duplicate = Clients
            .GroupBy(client => client.Supplier.Id, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Supplier id '{duplicate.Key}' is registered more than once.");
        }

        Suppliers = [.. Clients.Select(client => client.Supplier)];
        _clientsById = Clients.ToFrozenDictionary(client => client.Supplier.Id, StringComparer.Ordinal);
    }

    public IReadOnlyList<Supplier> Suppliers { get; }

    public IReadOnlyList<ISupplierClient> Clients { get; }

    public bool TryGetClient(string supplierId, [NotNullWhen(true)] out ISupplierClient? client) =>
        _clientsById.TryGetValue(supplierId, out client);
}
