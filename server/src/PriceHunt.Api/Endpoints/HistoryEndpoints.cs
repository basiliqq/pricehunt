using Microsoft.AspNetCore.Http.HttpResults;
using PriceHunt.Api.Contracts;
using PriceHunt.Api.Mapping;
using PriceHunt.Application.History;

namespace PriceHunt.Api.Endpoints;

internal static class HistoryEndpoints
{
    public static IEndpointRouteBuilder MapHistoryEndpoints(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/history", GetHistoryAsync)
            .WithName("GetPriceHistory")
            .WithSummary("Past supplier responses, filtered, sorted and paged on the server.")
            .WithTags("History")
            .ProducesValidationProblem();

        return routes;
    }

    private static async Task<Ok<PagedResponse<HistoryItemDto>>> GetHistoryAsync(
        [AsParameters] HistoryRequest request,
        IPriceHistoryService history,
        CancellationToken cancellationToken)
    {
        var page = await history.GetAsync(request.ToQuery(), cancellationToken);

        return TypedResults.Ok(page.ToResponse());
    }
}
