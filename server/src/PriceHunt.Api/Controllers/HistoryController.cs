using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using PriceHunt.Api.Contracts;
using PriceHunt.Api.Mapping;
using PriceHunt.Application.Common;
using PriceHunt.Application.History;

namespace PriceHunt.Api.Controllers;

/// <summary>
/// <c>GET /api/history</c>. The action stays thin: the mapper reads the query string, the application service
/// checks the rules and runs the query.
/// </summary>
/// <remarks>
/// The page the service returns is written to the response as it is. It is a read model made for this screen and
/// holds nothing the client should not see, so a second type with the same fields would only be a copy to keep
/// in step.
/// <para>
/// A value that cannot be read, or that breaks a rule, is reported by a <c>ValidationException</c>, which
/// <c>ValidationExceptionHandler</c> answers with the 400 documented on the action.
/// </para>
/// </remarks>
[ApiController]
[Route("api/history")]
public sealed class HistoryController(IPriceHistoryService history) : ControllerBase
{
    [HttpGet(Name = "GetPriceHistory")]
    [EndpointSummary("Past supplier responses, filtered, sorted and paged on the server.")]
    [ProducesResponseType<PagedResult<PriceHistoryItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
    public async Task<ActionResult<PagedResult<PriceHistoryItem>>> GetAsync(
        // The empty name ties the properties to the query string as it is. Without it, a query that contains
        // "request" or "request.page" would make model binding read every property under that prefix.
        [FromQuery(Name = "")] HistoryRequest request,
        CancellationToken cancellationToken)
    {
        return await history.GetAsync(request.ToQuery(), cancellationToken);
    }
}
