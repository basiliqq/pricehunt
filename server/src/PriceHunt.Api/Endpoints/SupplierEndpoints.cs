using Microsoft.AspNetCore.Http.HttpResults;
using PriceHunt.Api.Contracts;
using PriceHunt.Api.Mapping;
using PriceHunt.Application.Suppliers;

namespace PriceHunt.Api.Endpoints;

internal static class SupplierEndpoints
{
    public static IEndpointRouteBuilder MapSupplierEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/suppliers", GetSuppliers)
            .WithName("GetSuppliers")
            .WithSummary("The suppliers that can be searched and filtered by.")
            .WithTags("Suppliers");

        return routes;
    }

    private static Ok<SupplierDto[]> GetSuppliers(ISupplierRegistry registry) =>
        TypedResults.Ok(registry.Suppliers.Select(supplier => supplier.ToDto()).ToArray());
}
