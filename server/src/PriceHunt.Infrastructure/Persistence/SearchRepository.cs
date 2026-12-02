using Microsoft.EntityFrameworkCore;
using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Infrastructure.Persistence;

internal sealed class SearchRepository(IDbContextFactory<PriceHuntDbContext> contextFactory) : ISearchRepository
{
    public async Task AddAsync(Search search, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);

        if (search.IsInProgress)
        {
            throw new InvalidOperationException("Only a finished search can be stored.");
        }

        // A context per operation: a search streams for seconds, and nothing should hold a connection that long.
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        context.Searches.Add(search);

        // SaveChanges is one transaction: the search and all of its responses are stored together or not at all.
        await context.SaveChangesAsync(cancellationToken);
    }
}
