using PriceHunt.Application.Common;
using PriceHunt.Application.History;

namespace PriceHunt.Application.Abstractions;

/// <summary>
/// Read side of persistence. Separate from <see cref="ISearchRepository"/> because history is a query over
/// supplier responses, shaped for the screen, and never loads aggregates.
/// </summary>
public interface IPriceHistoryReader
{
    /// <param name="query">Already checked and tidied up by <see cref="PriceHistoryService"/>.</param>
    Task<PagedResult<PriceHistoryItem>> GetPageAsync(PriceHistoryQuery query, CancellationToken cancellationToken);
}
