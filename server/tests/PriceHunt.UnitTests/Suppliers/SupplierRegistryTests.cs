using PriceHunt.Application.Suppliers;
using PriceHunt.UnitTests.TestDoubles;

namespace PriceHunt.UnitTests.Suppliers;

public sealed class SupplierRegistryTests
{
    [Fact]
    public void Lists_suppliers_in_registration_order()
    {
        var registry = new SupplierRegistry([new ScriptedSupplier("b"), new ScriptedSupplier("a")]);

        Assert.Equal(["b", "a"], registry.Suppliers.Select(supplier => supplier.Id));
    }

    [Fact]
    public void Finds_a_client_by_supplier_id()
    {
        var atlas = new ScriptedSupplier("atlas");
        var registry = new SupplierRegistry([atlas]);

        Assert.True(registry.TryGetClient("atlas", out var client));
        Assert.Same(atlas, client);
        Assert.False(registry.TryGetClient("ATLAS", out _));
    }

    [Fact]
    public void Refuses_to_start_without_suppliers()
    {
        Assert.Throws<InvalidOperationException>(() => new SupplierRegistry([]));
    }

    [Fact]
    public void Refuses_duplicate_supplier_ids()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => new SupplierRegistry([new ScriptedSupplier("atlas"), new ScriptedSupplier("atlas")]));

        Assert.Contains("atlas", exception.Message, StringComparison.Ordinal);
    }
}
