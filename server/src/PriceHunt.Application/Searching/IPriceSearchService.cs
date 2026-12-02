using PriceHunt.Application.Common;

namespace PriceHunt.Application.Searching;

public interface IPriceSearchService
{
    /// <summary>
    /// Queries the selected suppliers concurrently and streams what happens as it happens.
    /// </summary>
    /// <remarks>
    /// The stream never waits for all suppliers: each answer is yielded the moment it arrives. It ends on its own
    /// when everyone has answered or when the configured deadline passes. Cancelling
    /// <paramref name="cancellationToken"/> stops the supplier calls that are still in flight; the search is
    /// stored in every case, including cancellation.
    /// <para>
    /// <see cref="SearchEnded"/> is yielded as soon as the search is over, before it is stored. The stream itself
    /// completes only after the search has been stored.
    /// </para>
    /// </remarks>
    /// <exception cref="ValidationException">
    /// The criteria are invalid. Thrown by this call itself, before anything is streamed.
    /// </exception>
    IAsyncEnumerable<SearchEvent> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken);
}
