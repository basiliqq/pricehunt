using System.Diagnostics;
using PriceHunt.Api.Contracts;
using PriceHunt.Application.Searching;

namespace PriceHunt.Api.Mapping;

/// <summary>
/// Translates between the wire contract of the search stream and the application's own models,
/// so that neither side has to change when the other does.
/// </summary>
internal static class SearchMappings
{
    public static SearchCriteria ToCriteria(this SearchRequest request) => new()
    {
        FromLocation = request.FromLocation,
        ToLocation = request.ToLocation,
        FromDate = request.FromDate,
        ToDate = request.ToDate,
        SupplierIds = request.SupplierIds,
    };

    public static SearchEventDto ToDto(this SearchEvent searchEvent) => searchEvent switch
    {
        SearchStarted started => new SearchStartedDto(
            started.SearchId,
            started.StartedAt,
            Milliseconds(started.MaxDuration),
            [.. started.Suppliers.Select(supplier => supplier.ToDto())]),

        QuoteReceived quote => new QuoteReceivedDto(
            quote.SearchId,
            quote.Supplier.Id,
            quote.Supplier.Name,
            quote.Price,
            Milliseconds(quote.ResponseTime)),

        SupplierFailed failure => new SupplierFailedDto(
            failure.SearchId,
            failure.Supplier.Id,
            failure.Supplier.Name,
            failure.Reason,
            Milliseconds(failure.ResponseTime)),

        SearchEnded ended => new SearchEndedDto(
            ended.SearchId,
            ended.Status,
            ended.RespondedCount,
            ended.SupplierCount,
            Milliseconds(ended.Duration)),

        _ => throw new UnreachableException($"Search event {searchEvent.GetType().Name} has no wire representation."),
    };

    private static int Milliseconds(TimeSpan duration) => (int)Math.Round(duration.TotalMilliseconds);
}
