using Microsoft.AspNetCore.SignalR;
using PriceHunt.Api.Contracts;
using PriceHunt.Api.Mapping;
using PriceHunt.Application.Common;
using PriceHunt.Application.Searching;

namespace PriceHunt.Api.Hubs;

/// <summary>
/// The live search endpoint. A client invokes <see cref="Search"/> as a server-to-client stream and receives one
/// item per event: <c>started</c>, then a <c>quote</c> or <c>failure</c> per supplier as each answers, then <c>ended</c>.
/// </summary>
/// <remarks>
/// Cancellation is part of the SignalR protocol. When the client disposes its stream subscription, or the
/// connection drops, SignalR cancels the token passed to <see cref="Search"/>; from there it flows through the
/// application service into every supplier call that is still running.
/// </remarks>
internal sealed class SearchHub(IPriceSearchService searchService, SearchDrain drain) : Hub
{
    public const string Route = "/hubs/search";

    private static readonly object ActiveSearchKey = new();

    public override Task OnConnectedAsync()
    {
        Context.Items[ActiveSearchKey] = new ActiveSearch();
        return base.OnConnectedAsync();
    }

    /// <param name="criteria">
    /// Read from the client's JSON as it is: every field is optional and nothing in it is trusted. The service
    /// validates it, so there is no separate request type that would repeat the same five fields.
    /// </param>
    /// <param name="cancellationToken">Cancelled by SignalR when the client stops the stream or disconnects.</param>
    public IAsyncEnumerable<SearchEventDto> Search(SearchCriteria criteria, CancellationToken cancellationToken)
    {
        if (criteria is null)
        {
            throw new HubException("A search request is required.");
        }

        var activeSearch = (ActiveSearch)Context.Items[ActiveSearchKey]!;
        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            // The service validates before it returns the stream, so a bad request fails right here
            // and a search that is already running on this connection is left alone.
            var events = searchService.SearchAsync(criteria, cancellation.Token);

            activeSearch.ReplaceWith(cancellation);

            return StreamAsync(events, activeSearch, cancellation, drain);
        }
        catch (ValidationException exception)
        {
            cancellation.Dispose();

            // HubException is the one exception type whose message SignalR passes on to the caller;
            // everything else is reported as a generic server error.
            throw new HubException(exception.Message, exception);
        }
        catch
        {
            cancellation.Dispose();
            throw;
        }
    }

    private static async IAsyncEnumerable<SearchEventDto> StreamAsync(
        IAsyncEnumerable<SearchEvent> events,
        ActiveSearch activeSearch,
        CancellationTokenSource cancellation,
        SearchDrain drain)
    {
        // In flight until the stream has completed, which is after the search has been stored:
        // a graceful shutdown waits for exactly that.
        drain.Enter();

        try
        {
            await foreach (var searchEvent in events)
            {
                yield return searchEvent.ToDto();
            }
        }
        finally
        {
            activeSearch.Release(cancellation);
            drain.Exit();
        }
    }
}
