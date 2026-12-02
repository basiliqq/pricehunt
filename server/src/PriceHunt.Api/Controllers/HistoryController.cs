using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using PriceHunt.Api.Contracts;
using PriceHunt.Api.Mapping;
using PriceHunt.Application.History;

namespace PriceHunt.Api.Controllers;

/// <summary>
/// <c>GET /api/history</c>. The action stays thin: the mapper reads the query string, the application service
/// checks the rules and runs the query.
/// </summary>
/// <remarks>
/// A value that cannot be read, or that breaks a rule, is reported by a <c>ValidationException</c>, which
/// <c>GlobalExceptionHandler</c> answers with the 400 documented on the action.
/// </remarks>
[ApiController]
[Route("api/history")]
public sealed class HistoryController(IPriceHistoryService history) : ControllerBase
{
    [HttpGet(Name = "GetPriceHistory")]
    [EndpointSummary("Past supplier responses, filtered, sorted and paged on the server.")]
    [ProducesResponseType<PagedResponse<HistoryItemDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<PagedResponse<HistoryItemDto>>> GetAsync(
        // The empty name ties the properties to the query string as it is. Without it, a query that contains
        // "request" or "request.page" would make model binding read every property under that prefix.
        [FromQuery(Name = "")] HistoryRequest request,
        CancellationToken cancellationToken)
    {
        var page = await history.GetAsync(request.ToQuery(), cancellationToken);

        return page.ToResponse();
    }
}
