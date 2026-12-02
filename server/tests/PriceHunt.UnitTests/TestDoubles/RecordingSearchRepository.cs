using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Searches;

namespace PriceHunt.UnitTests.TestDoubles;

internal sealed class RecordingSearchRepository : ISearchRepository
{
    public Exception? FailWith { get; init; }

    public List<Search> Saved { get; } = [];

    /// <summary>The token the service passed to the last save.</summary>
    public CancellationToken LastToken { get; private set; }

    public Task AddAsync(Search search, CancellationToken cancellationToken)
    {
        LastToken = cancellationToken;

        if (FailWith is not null)
        {
            return Task.FromException(FailWith);
        }

        Saved.Add(search);
        return Task.CompletedTask;
    }
}
