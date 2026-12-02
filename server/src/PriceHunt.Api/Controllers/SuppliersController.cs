using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using PriceHunt.Api.Contracts;
using PriceHunt.Api.Mapping;
using PriceHunt.Application.Suppliers;

namespace PriceHunt.Api.Controllers;

[ApiController]
[Route("api/suppliers")]
public sealed class SuppliersController(ISupplierRegistry registry) : ControllerBase
{
    [HttpGet(Name = "GetSuppliers")]
    [EndpointSummary("The suppliers that can be searched and filtered by.")]
    [ProducesResponseType<SupplierDto[]>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public ActionResult<SupplierDto[]> Get() =>
        registry.Suppliers.Select(supplier => supplier.ToDto()).ToArray();
}
