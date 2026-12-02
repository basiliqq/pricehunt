using PriceHunt.Application.Common;

namespace PriceHunt.Application.History;

public interface IPriceHistoryService
{
    /// <summary>Returns one page of past supplier responses matching the query.</summary>
    /// <exception cref="ValidationException">The query is invalid.</exception>
    Task<PagedResult<PriceHistoryItem>> GetAsync(PriceHistoryQuery query, CancellationToken cancellationToken);
}
