using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Searches;

namespace PriceHunt.IntegrationTests.Infrastructure;

/// <summary>
/// A repository whose write stays open until the test lets it finish, to show what waits for that write.
/// </summary>
internal sealed class GatedSearchRepository : ISearchRepository
{
    private readonly TaskCompletionSource<Search> _writeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _writeCompleted;

    public bool WriteCompleted => _writeCompleted;

    public async Task AddAsync(Search search, CancellationToken cancellationToken)
    {
        _writeStarted.TrySetResult(search);
        await _gate.Task;
        _writeCompleted = true;
    }

    /// <summary>Waits until the application starts writing a search and returns that search.</summary>
    public Task<Search> WriteStartedAsync(CancellationToken cancellationToken) =>
        _writeStarted.Task.WaitAsync(TestPatience.Limit, cancellationToken);

    public void LetWriteFinish() => _gate.TrySetResult();
}
