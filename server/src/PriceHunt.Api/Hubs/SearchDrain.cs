namespace PriceHunt.Api.Hubs;

/// <summary>
/// Holds a graceful shutdown until the searches in flight have been stored.
/// </summary>
/// <remarks>
/// When the host stops, SignalR closes its connections, which cancels every running search, but it does not wait
/// for the stream invocations to finish. A search stores itself as its last step, after it has been cancelled, so
/// without this the process could exit in the middle of that write and the search would be lost without a trace.
/// <para>
/// The hub counts a stream in when it starts and out when it has completed, and a stream completes only after its
/// search has been stored. "Nothing in flight" therefore means "nothing is left to write". Nothing has to be
/// cancelled here: by the time the host stops its services the searches are already on their way out.
/// </para>
/// </remarks>
internal sealed partial class SearchDrain(ILogger<SearchDrain> logger) : IHostedService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(25);

    private int _inFlight;

    public void Enter() => Interlocked.Increment(ref _inFlight);

    public void Exit() => Interlocked.Decrement(ref _inFlight);

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            // What is left of a search by now is one short write, so looking again every few milliseconds is enough.
            // The token is the host's shutdown timeout: a write that hangs cannot keep the process alive for ever.
            while (Volatile.Read(ref _inFlight) > 0)
            {
                await Task.Delay(CheckInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            LogGaveUp(logger, Volatile.Read(ref _inFlight));
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "Shutting down: gave up waiting, {Count} search(es) may not have been stored")]
    private static partial void LogGaveUp(ILogger logger, int count);
}
