using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PriceHunt.Application.Abstractions;
using PriceHunt.Application.Suppliers;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Application.Searching;

internal sealed partial class PriceSearchService(
    ISupplierRegistry suppliers,
    ISearchRepository repository,
    TimeProvider timeProvider,
    IOptions<SearchOptions> options,
    ILogger<PriceSearchService> logger) : IPriceSearchService
{
    private const string UnexpectedSupplierError = "Unexpected supplier error.";
    private const string InvalidPriceError = "The supplier returned an invalid price.";

    private readonly TimeSpan _maxDuration = options.Value.MaxDuration;

    public IAsyncEnumerable<SearchEvent> SearchAsync(SearchCriteria criteria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        // Validation is eager on purpose. An iterator runs nothing until it is enumerated, and by then the caller
        // is already streaming, so a bad request has to be rejected here, by the call itself.
        var plan = SearchPlanner.Plan(criteria, suppliers);

        return RunAsync(plan, cancellationToken);
    }

    private async IAsyncEnumerable<SearchEvent> RunAsync(
        SearchPlan plan,
        [EnumeratorCancellation] CancellationToken callerCancellation)
    {
        var startedAt = timeProvider.GetUtcNow();
        var startedTimestamp = timeProvider.GetTimestamp();
        var selected = plan.Suppliers.Select(client => client.Supplier).ToArray();

        var search = Search.Start(
            Guid.CreateVersion7(startedAt),
            plan.FromLocation,
            plan.ToLocation,
            plan.FromDate,
            plan.ToDate,
            selected,
            startedAt);

        // One token for every supplier call: it fires when the deadline passes or when the caller goes away.
        using var deadline = new CancellationTokenSource(_maxDuration, timeProvider);
        using var supplierCancellation = CancellationTokenSource.CreateLinkedTokenSource(callerCancellation, deadline.Token);

        LogSearchStarted(logger, search.Id, plan.FromLocation, plan.ToLocation, selected.Length);

        // All calls start here, concurrently. Each of them completes with the event to send, or with nothing,
        // and never throws, which is what keeps one supplier's failure from touching the others.
        var request = new QuoteRequest(plan.FromLocation, plan.ToLocation, plan.FromDate, plan.ToDate);
        var calls = plan.Suppliers
            .Select(client => QuerySupplierAsync(search.Id, client, request, supplierCancellation.Token))
            .ToArray();

        try
        {
            yield return new SearchStarted(search.Id, startedAt, _maxDuration, selected);

            // WhenEach hands tasks over in completion order, so every answer is streamed the moment it arrives.
            await foreach (var call in Task.WhenEach(calls))
            {
                // A call that was cut short by the deadline or by the caller has no answer, and matches neither case.
                switch (await call)
                {
                    case QuoteReceived quote:
                        search.RecordQuote(quote.Supplier, quote.Price, quote.ResponseTime, timeProvider.GetUtcNow());
                        yield return quote;
                        break;

                    case SupplierFailed failure:
                        search.RecordFailure(failure.Supplier, failure.Reason, failure.ResponseTime, timeProvider.GetUtcNow());
                        yield return failure;
                        break;
                }
            }

            // Everyone has answered, or the deadline has passed, or the caller has cancelled.
            Finish(search, timeProvider.GetElapsedTime(startedTimestamp), deadline.Token, callerCancellation);

            // The client is told straight away, before the search is stored: the time limit is a promise to
            // the user and must not depend on how quickly the database answers. A cancelled search has
            // no one left to tell.
            if (search.Status != SearchStatus.Cancelled)
            {
                yield return new SearchEnded(
                    search.Id,
                    search.Status,
                    search.RespondedCount,
                    selected.Length,
                    TimeSpan.FromMilliseconds(search.DurationMs));
            }
        }
        finally
        {
            // Reached on every way out, including a consumer that simply stops enumerating.
            // Whatever is still in flight stops now.
            await supplierCancellation.CancelAsync();

            if (search.IsInProgress)
            {
                // The consumer walked away before the search could finish by itself.
                Finish(search, timeProvider.GetElapsedTime(startedTimestamp), deadline.Token, callerCancellation);
            }

            LogSearchFinished(logger, search.Id, search.Status, search.RespondedCount, selected.Length, search.DurationMs);

            // The stream completes only after this, so for a consumer "stream completed" means "search stored".
            await SaveAsync(search);
        }
    }

    private static void Finish(Search search, TimeSpan duration, CancellationToken deadline, CancellationToken callerCancellation)
    {
        if (!search.IsAwaitingSuppliers)
        {
            search.Complete(duration);
        }
        else if (deadline.IsCancellationRequested && !callerCancellation.IsCancellationRequested)
        {
            search.TimeOut(duration);
        }
        else
        {
            // The caller cancelled, or abandoned the stream before the deadline.
            search.Cancel(duration);
        }
    }

    /// <summary>
    /// Asks one supplier and returns the event to send: its price or its failure. Returns <c>null</c> when the call
    /// was cut short by the deadline or by the caller. Never throws.
    /// </summary>
    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Isolation boundary: whatever a supplier adapter throws becomes that supplier's outcome and nothing more.")]
    private async Task<SearchEvent?> QuerySupplierAsync(
        Guid searchId,
        ISupplierClient client,
        QuoteRequest request,
        CancellationToken cancellationToken)
    {
        var supplier = client.Supplier;
        var started = timeProvider.GetTimestamp();

        try
        {
            // WaitAsync makes the deadline binding even for an adapter that ignores its token.
            var quote = await client.GetQuoteAsync(request, cancellationToken).WaitAsync(cancellationToken);
            var responseTime = timeProvider.GetElapsedTime(started);

            // An adapter's data is trusted no more than its availability. The price is rounded here, once, so that
            // the amount streamed to the client is the amount that gets stored; an answer that is not a usable
            // price is that supplier's failure, like an exception would be.
            var price = SupplierResponse.RoundPrice(quote.Price);
            if (price <= 0)
            {
                LogInvalidPrice(logger, supplier.Id, quote.Price);
                return new SupplierFailed(searchId, supplier, InvalidPriceError, responseTime);
            }

            return new QuoteReceived(searchId, supplier, price, responseTime);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (SupplierException exception) when (!string.IsNullOrWhiteSpace(exception.Message))
        {
            // A failure the adapter reported on purpose: its message is meant for the user, and it is an expected
            // event, so it is logged as one line without a stack trace.
            LogSupplierFailed(logger, supplier.Id, exception.Message);

            return new SupplierFailed(searchId, supplier, exception.Message, timeProvider.GetElapsedTime(started));
        }
        catch (Exception exception)
        {
            // Anything else is a defect in the adapter. The details go to the log, never to the user.
            LogSupplierFaulted(logger, exception, supplier.Id);

            return new SupplierFailed(searchId, supplier, UnexpectedSupplierError, timeProvider.GetElapsedTime(started));
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "The user already has their prices; failing to record history must not turn a finished search into an error.")]
    private async Task SaveAsync(Search search)
    {
        try
        {
            // CancellationToken.None on purpose: when the caller has cancelled, their token is already signalled,
            // yet the search, now with status Cancelled, still has to be recorded.
            await repository.AddAsync(search, CancellationToken.None);
        }
        catch (Exception exception)
        {
            LogSearchNotSaved(logger, exception, search.Id);
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information,
        Message = "Search {SearchId} started: {FromLocation} -> {ToLocation}, {SupplierCount} supplier(s)")]
    private static partial void LogSearchStarted(ILogger logger, Guid searchId, string fromLocation, string toLocation, int supplierCount);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information,
        Message = "Search {SearchId} finished as {Status}: {RespondedCount} of {SupplierCount} supplier(s) responded in {DurationMs} ms")]
    private static partial void LogSearchFinished(ILogger logger, Guid searchId, SearchStatus status, int respondedCount, int supplierCount, int durationMs);

    [LoggerMessage(EventId = 3, Level = LogLevel.Warning, Message = "Supplier {SupplierId} failed: {Reason}")]
    private static partial void LogSupplierFailed(ILogger logger, string supplierId, string reason);

    [LoggerMessage(EventId = 4, Level = LogLevel.Error, Message = "Search {SearchId} could not be saved")]
    private static partial void LogSearchNotSaved(ILogger logger, Exception exception, Guid searchId);

    [LoggerMessage(EventId = 5, Level = LogLevel.Error, Message = "Supplier {SupplierId} failed unexpectedly")]
    private static partial void LogSupplierFaulted(ILogger logger, Exception exception, string supplierId);

    [LoggerMessage(EventId = 6, Level = LogLevel.Warning, Message = "Supplier {SupplierId} returned an invalid price: {Price}")]
    private static partial void LogInvalidPrice(ILogger logger, string supplierId, decimal price);
}
