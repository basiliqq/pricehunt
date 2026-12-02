namespace PriceHunt.Api.Hubs;

/// <summary>
/// The one search a connection may have running. Starting another search cancels the current one on the server,
/// whether or not the client remembered to cancel it itself.
/// </summary>
/// <remarks>
/// Stream invocations run concurrently with the rest of the connection's messages, so the handover from one search
/// to the next is guarded by a lock.
/// </remarks>
internal sealed class ActiveSearch
{
    private readonly Lock _gate = new();
    private CancellationTokenSource? _current;

    /// <summary>Makes <paramref name="next"/> the connection's active search and cancels the one it replaces.</summary>
    public void ReplaceWith(CancellationTokenSource next)
    {
        lock (_gate)
        {
            // CancelAsync only flips the token here. Its callbacks, and with them the whole teardown of the
            // previous search, run on the thread pool instead of inside this lock.
            _ = _current?.CancelAsync();
            _current = next;
        }
    }

    /// <summary>Called by a search when its stream ends, however it ends.</summary>
    public void Release(CancellationTokenSource finished)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_current, finished))
            {
                _current = null;
            }

            // Disposed under the same lock that guards cancellation, so ReplaceWith can never touch a disposed source.
            finished.Dispose();
        }
    }
}
