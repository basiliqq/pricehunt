using System.Diagnostics;
using PriceHunt.Api.Contracts;
using PriceHunt.Application.Searching;

namespace PriceHunt.Api.Mapping;

/// <summary>
/// Turns the application's search events into the wire contract of the search stream. The two differ: on the wire
/// an event names its type, carries the supplier as an id and a name, and gives times in whole milliseconds.
/// </summary>
internal static class SearchMappings
{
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
