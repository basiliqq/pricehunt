namespace PriceHunt.Api.Hubs;

/// <summary>
/// Holds a graceful shutdown until the searches in flight have been stored.
/// </summary>
/// <remarks>
/// When the host stops, SignalR closes its connections, which cancels every running search, but it does not wait
/// for the stream invocations to finish. A search stores itself as its last step, after it has been cancelled, so
/// without this the process could exit in the middle of that write and the search would be lost without a trace.
/// <para>
/// Nothing has to be cancelled here: by the time the host stops its services the searches are already on their
/// way out, and all that is left is the short tail in which each of them is written to the database.
/// </para>
/// </remarks>
internal sealed partial class SearchDrainService(SearchesInFlight searches, ILogger<SearchDrainService> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        var running = searches.Count;
        if (running == 0)
        {
            return;
        }

        LogWaiting(logger, running);

        try
        {
            // The token is the host's shutdown timeout: a write that hangs cannot keep the process alive for ever.
            await searches.WhenDrainedAsync().WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            LogGaveUp(logger, searches.Count);
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information,
        Message = "Shutting down: waiting for {Count} search(es) in flight to be stored")]
    private static partial void LogWaiting(ILogger logger, int count);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning,
        Message = "Shutting down: gave up waiting, {Count} search(es) may not have been stored")]
    private static partial void LogGaveUp(ILogger logger, int count);
}
