namespace PriceHunt.Api.Hubs;

/// <summary>
/// Counts the search streams that are running, so that a graceful shutdown can wait for them to finish.
/// </summary>
/// <remarks>
/// A stream counts as running from its first item until it has completed, and a search completes only after it has
/// been stored. "No searches in flight" therefore means "nothing is left to write".
/// </remarks>
internal sealed class SearchesInFlight
{
    private readonly Lock _gate = new();
    private int _count;
    private TaskCompletionSource? _drained;

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    public void Enter()
    {
        lock (_gate)
        {
            _count++;
        }
    }

    public void Exit()
    {
        lock (_gate)
        {
            _count--;

            if (_count == 0)
            {
                _drained?.TrySetResult();
                _drained = null;
            }
        }
    }

    /// <summary>Completes when no search is running; at once if none is.</summary>
    public Task WhenDrainedAsync()
    {
        lock (_gate)
        {
            if (_count == 0)
            {
                return Task.CompletedTask;
            }

            // Continuations run asynchronously, so whoever is waiting never resumes inside the lock of Exit.
            _drained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _drained.Task;
        }
    }
}
