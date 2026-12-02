using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PriceHunt.Application.Abstractions;
using PriceHunt.Application.Common;
using PriceHunt.Application.Searching;
using PriceHunt.Application.Suppliers;
using PriceHunt.Domain.Searches;
using PriceHunt.UnitTests.TestDoubles;

namespace PriceHunt.UnitTests.Searching;

/// <summary>
/// The search pipeline, driven step by step. Time is virtual (<see cref="FakeTimeProvider"/>) and suppliers answer
/// only when told to, so nothing here sleeps and every ordering is deterministic.
/// </summary>
public sealed class PriceSearchServiceTests
{
    private const int TestTimeoutMs = 10_000;

    private static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(6);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly RecordingSearchRepository _repository = new();

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Streams_each_response_as_soon_as_it_arrives()
    {
        var (a, b, c) = (new ScriptedSupplier("a"), new ScriptedSupplier("b"), new ScriptedSupplier("c"));
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a, b, c);

        var started = await search.NextAsync<SearchStarted>();
        Assert.Equal(["a", "b", "c"], started.Suppliers.Select(supplier => supplier.Id));
        Assert.Equal(MaxDuration, started.MaxDuration);

        // Answers arrive in a different order than the suppliers were listed in.
        b.Answer(300m);
        Assert.Equal("b", (await search.NextAsync<QuoteReceived>()).Supplier.Id);

        c.Answer(200m);
        Assert.Equal("c", (await search.NextAsync<QuoteReceived>()).Supplier.Id);

        a.Answer(100m);
        var last = await search.NextAsync<QuoteReceived>();
        Assert.Equal("a", last.Supplier.Id);
        Assert.Equal(100m, last.Price);

        var ended = await search.NextAsync<SearchEnded>();
        Assert.Equal(started.SearchId, ended.SearchId);
        Assert.Equal(SearchStatus.Completed, ended.Status);
        Assert.Equal(3, ended.RespondedCount);
        Assert.Equal(3, ended.SupplierCount);

        await search.AssertFinishedAsync();
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Completes_as_soon_as_everyone_has_answered_without_waiting_for_the_deadline()
    {
        var a = new ScriptedSupplier("a");
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a);
        await search.NextAsync<SearchStarted>();

        a.Answer(100m);
        await search.NextAsync<QuoteReceived>();

        // No virtual time has passed at all.
        var ended = await search.NextAsync<SearchEnded>();
        Assert.Equal(SearchStatus.Completed, ended.Status);
        Assert.Equal(TimeSpan.Zero, ended.Duration);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_failing_supplier_does_not_affect_the_others()
    {
        var (a, b) = (new ScriptedSupplier("a"), new ScriptedSupplier("b"));
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a, b);
        await search.NextAsync<SearchStarted>();

        a.Fail(new SupplierException("Supplier A is temporarily unavailable."));
        var failure = await search.NextAsync<SupplierFailed>();
        Assert.Equal("a", failure.Supplier.Id);
        Assert.Equal("Supplier A is temporarily unavailable.", failure.Reason);

        b.Answer(250m);
        Assert.Equal(250m, (await search.NextAsync<QuoteReceived>()).Price);

        // A failure is still a response: both suppliers answered, so the search completed.
        var ended = await search.NextAsync<SearchEnded>();
        Assert.Equal(SearchStatus.Completed, ended.Status);
        Assert.Equal(2, ended.RespondedCount);
        await search.AssertFinishedAsync();

        var saved = Assert.Single(_repository.Saved);
        var failed = Assert.Single(saved.Responses, response => response.SupplierId == "a");
        Assert.Equal(SupplierResponseStatus.Failed, failed.Status);
        Assert.Equal("Supplier A is temporarily unavailable.", failed.Error);
        Assert.Null(failed.Price);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task An_unexpected_supplier_exception_is_reported_without_leaking_its_details()
    {
        var a = new ScriptedSupplier("a");
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a);
        await search.NextAsync<SearchStarted>();

        a.Fail(new InvalidOperationException("connection string: Server=internal-db;Password=hunter2"));

        var failure = await search.NextAsync<SupplierFailed>();
        Assert.Equal("Unexpected supplier error.", failure.Reason);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_supplier_failure_without_a_message_is_reported_as_unexpected()
    {
        var a = new ScriptedSupplier("a");
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a);
        await search.NextAsync<SearchStarted>();

        a.Fail(new SupplierException(" "));

        Assert.Equal("Unexpected supplier error.", (await search.NextAsync<SupplierFailed>()).Reason);
    }

    [Theory(Timeout = TestTimeoutMs)]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(0.004)] // rounds to nothing
    public async Task A_supplier_that_answers_with_an_unusable_price_fails_alone(double price)
    {
        var (broken, healthy) = (new ScriptedSupplier("broken"), new ScriptedSupplier("healthy"));
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, broken, healthy);
        await search.NextAsync<SearchStarted>();

        broken.Answer((decimal)price);
        var failure = await search.NextAsync<SupplierFailed>();
        Assert.Equal("broken", failure.Supplier.Id);
        Assert.Equal("The supplier returned an invalid price.", failure.Reason);

        // The search carries on: the other supplier's price arrives and the search completes.
        healthy.Answer(250m);
        Assert.Equal(250m, (await search.NextAsync<QuoteReceived>()).Price);
        Assert.Equal(SearchStatus.Completed, (await search.NextAsync<SearchEnded>()).Status);
        await search.AssertFinishedAsync();

        var saved = Assert.Single(_repository.Saved);
        var failed = Assert.Single(saved.Responses, response => response.SupplierId == "broken");
        Assert.Equal(SupplierResponseStatus.Failed, failed.Status);
        Assert.Null(failed.Price);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Streams_a_price_exactly_as_it_is_stored()
    {
        var a = new ScriptedSupplier("a");
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a);
        await search.NextAsync<SearchStarted>();

        a.Answer(1234.565m);

        // Rounded to cents before it is streamed, so the live list and the history can never disagree.
        Assert.Equal(1234.57m, (await search.NextAsync<QuoteReceived>()).Price);
        await search.NextAsync<SearchEnded>();
        await search.AssertFinishedAsync();
        Assert.Equal(1234.57m, Assert.Single(Assert.Single(_repository.Saved).Responses).Price);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Times_out_at_the_deadline_with_the_results_collected_so_far()
    {
        var (fast, silent) = (new ScriptedSupplier("fast"), new ScriptedSupplier("silent"));
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, fast, silent);
        await search.NextAsync<SearchStarted>();

        fast.Answer(100m);
        await search.NextAsync<QuoteReceived>();

        var ending = search.NextAsync<SearchEnded>();
        _time.Advance(MaxDuration);
        var ended = await ending;

        Assert.Equal(SearchStatus.TimedOut, ended.Status);
        Assert.Equal(1, ended.RespondedCount);
        Assert.Equal(2, ended.SupplierCount);
        Assert.Equal(MaxDuration, ended.Duration);
        await search.AssertFinishedAsync();

        // The deadline reached the supplier call itself.
        Assert.True(silent.ReceivedToken.IsCancellationRequested);

        // The supplier that stayed silent is on record as timed out.
        var saved = Assert.Single(_repository.Saved);
        Assert.Equal(SearchStatus.TimedOut, saved.Status);
        var timedOut = Assert.Single(saved.Responses, response => response.SupplierId == "silent");
        Assert.Equal(SupplierResponseStatus.TimedOut, timedOut.Status);
        Assert.Equal(6000, timedOut.ResponseTimeMs);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_supplier_that_ignores_cancellation_cannot_hold_the_search_past_the_deadline()
    {
        var stubborn = new ScriptedSupplier("stubborn") { IgnoresCancellation = true };
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, stubborn);
        await search.NextAsync<SearchStarted>();

        var ending = search.NextAsync<SearchEnded>();
        _time.Advance(MaxDuration);

        Assert.Equal(SearchStatus.TimedOut, (await ending).Status);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Measures_the_response_time_of_each_supplier()
    {
        var (a, b) = (new ScriptedSupplier("a"), new ScriptedSupplier("b"));
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a, b);
        await search.NextAsync<SearchStarted>();

        _time.Advance(TimeSpan.FromMilliseconds(800));
        a.Answer(100m);
        Assert.Equal(TimeSpan.FromMilliseconds(800), (await search.NextAsync<QuoteReceived>()).ResponseTime);

        _time.Advance(TimeSpan.FromMilliseconds(1700));
        b.Answer(200m);
        Assert.Equal(TimeSpan.FromMilliseconds(2500), (await search.NextAsync<QuoteReceived>()).ResponseTime);

        await search.NextAsync<SearchEnded>();
        await search.AssertFinishedAsync();

        var saved = Assert.Single(_repository.Saved);
        Assert.Equal(2500, saved.DurationMs);
        Assert.Equal([800, 2500], saved.Responses.Select(response => response.ResponseTimeMs));
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Cancellation_by_the_caller_stops_the_supplier_calls_and_is_still_recorded()
    {
        var (answered, pending) = (new ScriptedSupplier("answered"), new ScriptedSupplier("pending"));
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var search = Start(Criteria(), caller.Token, answered, pending);
        await search.NextAsync<SearchStarted>();

        answered.Answer(100m);
        await search.NextAsync<QuoteReceived>();

        await caller.CancelAsync();

        // The stream just ends: there is nobody left to send "ended" to.
        await search.AssertFinishedAsync();

        // Cancellation propagated into the supplier call that was still running.
        Assert.True(pending.ReceivedToken.IsCancellationRequested);

        var saved = Assert.Single(_repository.Saved);
        Assert.Equal(SearchStatus.Cancelled, saved.Status);
        Assert.Equal(["answered"], saved.Responses.Select(response => response.SupplierId));

        // The save must not use the caller's token, which is already cancelled at that point.
        Assert.False(_repository.LastToken.CanBeCanceled);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Abandoning_the_stream_cancels_the_supplier_calls()
    {
        var a = new ScriptedSupplier("a");
        var search = Start(Criteria(), TestContext.Current.CancellationToken, a);
        await search.NextAsync<SearchStarted>();

        // The consumer stops enumerating without cancelling anything, as "await foreach ... break" would.
        await search.DisposeAsync();

        Assert.True(a.ReceivedToken.IsCancellationRequested);
        Assert.Equal(SearchStatus.Cancelled, Assert.Single(_repository.Saved).Status);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Announces_the_end_without_waiting_for_the_database()
    {
        var a = new ScriptedSupplier("a");
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a);
        await search.NextAsync<SearchStarted>();

        a.Answer(100m);
        await search.NextAsync<QuoteReceived>();
        await search.NextAsync<SearchEnded>();

        // The client already knows the search is over: the time limit does not depend on the database.
        Assert.Empty(_repository.Saved);

        // The stream completes only once the search has been stored.
        await search.AssertFinishedAsync();
        Assert.Equal(SearchStatus.Completed, Assert.Single(_repository.Saved).Status);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_search_that_cannot_be_saved_still_ends_normally()
    {
        var repository = new RecordingSearchRepository { FailWith = new InvalidOperationException("database is locked") };
        var a = new ScriptedSupplier("a");
        await using var search = Start(Criteria(), repository, TestContext.Current.CancellationToken, a);
        await search.NextAsync<SearchStarted>();

        a.Answer(100m);
        await search.NextAsync<QuoteReceived>();

        Assert.Equal(SearchStatus.Completed, (await search.NextAsync<SearchEnded>()).Status);

        // The failed write is logged, not thrown: the stream closes cleanly.
        await search.AssertFinishedAsync();
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Queries_only_the_selected_suppliers()
    {
        var (a, b) = (new ScriptedSupplier("a"), new ScriptedSupplier("b"));
        await using var search = Start(Criteria() with { SupplierIds = ["b"] }, TestContext.Current.CancellationToken, a, b);

        var started = await search.NextAsync<SearchStarted>();

        Assert.Equal(["b"], started.Suppliers.Select(supplier => supplier.Id));
        Assert.False(a.WasCalled);
        Assert.True(b.WasCalled);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Passes_the_route_and_the_dates_to_the_suppliers()
    {
        var a = new ScriptedSupplier("a");
        await using var search = Start(Criteria(), TestContext.Current.CancellationToken, a);
        await search.NextAsync<SearchStarted>();

        Assert.Equal(
            new QuoteRequest("Shanghai", "Rotterdam", new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 20)),
            a.ReceivedRequest);
    }

    [Fact]
    public void Rejects_invalid_criteria_before_anything_is_streamed()
    {
        var a = new ScriptedSupplier("a");
        var service = CreateService(_repository, a);

        // The call itself throws: no enumeration is needed to find out the request is bad.
        var exception = Assert.Throws<ValidationException>(
            () => service.SearchAsync(Criteria() with { ToLocation = " " }, TestContext.Current.CancellationToken));

        Assert.Contains("toLocation", exception.Errors.Keys);
        Assert.False(a.WasCalled);
        Assert.Empty(_repository.Saved);
    }

    private static SearchCriteria Criteria() => new()
    {
        FromLocation = "Shanghai",
        ToLocation = "Rotterdam",
        FromDate = new DateOnly(2026, 12, 10),
        ToDate = new DateOnly(2026, 12, 20),
    };

    private SearchStream Start(SearchCriteria criteria, CancellationToken cancellationToken, params ScriptedSupplier[] suppliers) =>
        Start(criteria, _repository, cancellationToken, suppliers);

    private SearchStream Start(
        SearchCriteria criteria,
        RecordingSearchRepository repository,
        CancellationToken cancellationToken,
        params ScriptedSupplier[] suppliers) =>
        new(CreateService(repository, suppliers).SearchAsync(criteria, cancellationToken).GetAsyncEnumerator(CancellationToken.None));

    private PriceSearchService CreateService(RecordingSearchRepository repository, params ScriptedSupplier[] suppliers) =>
        new(
            new SupplierRegistry(suppliers),
            repository,
            _time,
            Options.Create(new SearchOptions { MaxDuration = MaxDuration }),
            NullLogger<PriceSearchService>.Instance);

    /// <summary>Reads the event stream one step at a time and fails loudly when the next event is not the expected one.</summary>
    private sealed class SearchStream(IAsyncEnumerator<SearchEvent> events) : IAsyncDisposable
    {
        public async Task<TEvent> NextAsync<TEvent>()
            where TEvent : SearchEvent
        {
            Assert.True(await events.MoveNextAsync(), $"The stream ended while {typeof(TEvent).Name} was expected.");
            return Assert.IsType<TEvent>(events.Current);
        }

        public async Task AssertFinishedAsync() => Assert.False(await events.MoveNextAsync(), "The stream was expected to be over.");

        public ValueTask DisposeAsync() => events.DisposeAsync();
    }
}
