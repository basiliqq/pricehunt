using PriceHunt.Api.Contracts;
using PriceHunt.Domain.Suppliers;

namespace PriceHunt.Api.Mapping;

internal static class SupplierMappings
{
    public static SupplierDto ToDto(this Supplier supplier) => new(supplier.Id, supplier.Name);
}
