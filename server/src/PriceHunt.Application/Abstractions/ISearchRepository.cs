using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.Abstractions;

/// <summary>Write side of persistence: stores a finished search together with all of its supplier responses.</summary>
public interface ISearchRepository
{
    /// <summary>Stores the search and its responses atomically.</summary>
    Task AddAsync(Search search, CancellationToken cancellationToken);
}
