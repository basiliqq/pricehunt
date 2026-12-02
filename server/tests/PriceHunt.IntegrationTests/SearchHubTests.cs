using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PriceHunt.Domain.Searches;
using PriceHunt.IntegrationTests.Infrastructure;

namespace PriceHunt.IntegrationTests;

/// <summary>
/// The live search, end to end: a real SignalR client, the real hub and pipeline, a real SQLite database.
/// </summary>
public sealed class SearchHubTests : IAsyncDisposable
{
    private const int TestTimeoutMs = 60_000;

    private readonly PriceHuntApiFactory _api = new();

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Streams_each_supplier_response_as_it_arrives_and_then_ends()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = await _api.ConnectAsync(ct);
        await using var stream = SearchStream.Start(connection, Request(), ct);

        var started = await stream.NextAsync("started");
        Assert.Equal(
            ["atlas", "bravo", "charlie"],
            started.GetProperty("suppliers").EnumerateArray().Select(supplier => supplier.GetProperty("id").GetString()));
        Assert.Equal(30_000, started.GetProperty("timeoutMs").GetInt32());
        var searchId = started.GetProperty("searchId").GetGuid();

        // The suppliers received the route and the dates that were asked for.
        var atlas = await _api.Atlas.NextCallAsync(ct);
        var bravo = await _api.Bravo.NextCallAsync(ct);
        var charlie = await _api.Charlie.NextCallAsync(ct);
        Assert.Equal("Shanghai", atlas.Request.FromLocation);
        Assert.Equal(new DateOnly(2026, 12, 20), atlas.Request.ToDate);

        // Answers come back in a different order than the suppliers were asked in.
        charlie.Answer(1500.5m);
        var first = await stream.NextAsync("quote");
        Assert.Equal(searchId, first.GetProperty("searchId").GetGuid());
        Assert.Equal("charlie", first.GetProperty("supplierId").GetString());
        Assert.Equal("Charlie Cargo", first.GetProperty("supplierName").GetString());
        Assert.Equal(1500.5m, first.GetProperty("price").GetDecimal());
        Assert.True(first.GetProperty("responseTimeMs").GetInt32() >= 0);

        atlas.Fail("Atlas Freight is temporarily unavailable.");
        var failure = await stream.NextAsync("failure");
        Assert.Equal("atlas", failure.GetProperty("supplierId").GetString());
        Assert.Equal("Atlas Freight is temporarily unavailable.", failure.GetProperty("reason").GetString());

        bravo.Answer(990m);
        Assert.Equal("bravo", (await stream.NextAsync("quote")).GetProperty("supplierId").GetString());

        var ended = await stream.NextAsync("ended");
        Assert.Equal("completed", ended.GetProperty("status").GetString());
        Assert.Equal(3, ended.GetProperty("respondedCount").GetInt32());
        Assert.Equal(3, ended.GetProperty("supplierCount").GetInt32());

        await stream.AssertCompletedAsync();
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Stores_the_search_and_every_supplier_response()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = await _api.ConnectAsync(ct);
        await using var stream = SearchStream.Start(connection, Request(supplierIds: ["atlas", "bravo"]), ct);
        await stream.NextAsync("started");

        (await _api.Atlas.NextCallAsync(ct)).Answer(1234.56m);
        await stream.NextAsync("quote");
        (await _api.Bravo.NextCallAsync(ct)).Fail("bravo lines is temporarily unavailable.");
        await stream.NextAsync("failure");
        await stream.NextAsync("ended");

        // "ended" comes first; the stream completes once the search has been stored.
        await stream.AssertCompletedAsync();
        var search = await _api.WaitForSearchAsync(_ => true, ct);

        Assert.Equal(SearchStatus.Completed, search.Status);
        Assert.Equal("Shanghai", search.FromLocation);
        Assert.Equal("Rotterdam", search.ToLocation);
        Assert.Equal(new DateOnly(2026, 12, 10), search.FromDate);
        Assert.Equal(new DateOnly(2026, 12, 20), search.ToDate);
        Assert.Equal(["atlas", "bravo"], search.SupplierIds);
        Assert.True(search.StartedAt > DateTimeOffset.UtcNow.AddMinutes(-5));

        var succeeded = Assert.Single(search.Responses, response => response.SupplierId == "atlas");
        Assert.Equal(SupplierResponseStatus.Succeeded, succeeded.Status);
        Assert.Equal(1234.56m, succeeded.Price);
        Assert.Equal("Atlas Freight", succeeded.SupplierName);

        var failed = Assert.Single(search.Responses, response => response.SupplierId == "bravo");
        Assert.Equal(SupplierResponseStatus.Failed, failed.Status);
        Assert.Null(failed.Price);
        Assert.Equal("bravo lines is temporarily unavailable.", failed.Error);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Ends_gracefully_at_the_deadline_with_the_results_collected_so_far()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var api = new PriceHuntApiFactory { MaxDuration = TimeSpan.FromMilliseconds(400) };
        await using var connection = await api.ConnectAsync(ct);
        await using var stream = SearchStream.Start(connection, Request(supplierIds: ["atlas", "bravo"]), ct);
        await stream.NextAsync("started");

        (await api.Atlas.NextCallAsync(ct)).Answer(1000m);
        await stream.NextAsync("quote");
        var silent = await api.Bravo.NextCallAsync(ct);

        // Bravo never answers. The server gives up on its own and says so.
        var ended = await stream.NextAsync("ended");
        Assert.Equal("timedOut", ended.GetProperty("status").GetString());
        Assert.Equal(1, ended.GetProperty("respondedCount").GetInt32());
        Assert.Equal(2, ended.GetProperty("supplierCount").GetInt32());
        await stream.AssertCompletedAsync();

        // The deadline reached the supplier call that was still running...
        await silent.WhenCancelledAsync(ct);

        // ...and the silent supplier is on record.
        var search = await api.WaitForSearchAsync(_ => true, ct);
        Assert.Equal(SearchStatus.TimedOut, search.Status);
        Assert.Equal(
            SupplierResponseStatus.TimedOut,
            Assert.Single(search.Responses, response => response.SupplierId == "bravo").Status);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Closing_the_stream_cancels_the_supplier_calls_and_records_the_search_as_cancelled()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = await _api.ConnectAsync(ct);
        using var clientCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var stream = SearchStream.Start(connection, Request(), clientCancellation.Token);
        await stream.NextAsync("started");

        (await _api.Atlas.NextCallAsync(ct)).Answer(1000m);
        await stream.NextAsync("quote");
        var bravo = await _api.Bravo.NextCallAsync(ct);
        var charlie = await _api.Charlie.NextCallAsync(ct);

        // The client stops listening; SignalR sends a CancelInvocation message.
        await clientCancellation.CancelAsync();

        await bravo.WhenCancelledAsync(ct);
        await charlie.WhenCancelledAsync(ct);

        var search = await _api.WaitForSearchAsync(_ => true, ct);
        Assert.Equal(SearchStatus.Cancelled, search.Status);
        Assert.Equal(["atlas"], search.Responses.Select(response => response.SupplierId));
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Losing_the_connection_cancels_the_supplier_calls()
    {
        var ct = TestContext.Current.CancellationToken;
        var connection = await _api.ConnectAsync(ct);
        var stream = SearchStream.Start(connection, Request(), ct);
        await stream.NextAsync("started");
        var atlas = await _api.Atlas.NextCallAsync(ct);

        // As when the browser tab is closed.
        await connection.DisposeAsync();

        await atlas.WhenCancelledAsync(ct);
        Assert.Equal(SearchStatus.Cancelled, (await _api.WaitForSearchAsync(_ => true, ct)).Status);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task Stopping_the_host_waits_until_the_search_in_flight_has_been_stored()
    {
        var ct = TestContext.Current.CancellationToken;
        var repository = new GatedSearchRepository();
        await using var api = new PriceHuntApiFactory { Repository = repository };
        await using var connection = await api.ConnectAsync(ct);
        var stream = SearchStream.Start(connection, Request(), ct);
        await stream.NextAsync("started");
        (await api.Atlas.NextCallAsync(ct)).Answer(1000m);
        await stream.NextAsync("quote");

        // As Ctrl+C on the API does, while two suppliers have not answered yet.
        var stopping = api.Services.GetRequiredService<IHost>().StopAsync(ct);

        // The search is cut short and written with what it had...
        var search = await repository.WriteStartedAsync(ct);
        Assert.Equal(SearchStatus.Cancelled, search.Status);
        Assert.Equal(["atlas"], search.Responses.Select(response => response.SupplierId));

        // ...and the host does not finish stopping while that write is still in progress. Without the wait
        // it stops within milliseconds, the process exits, and the search is lost.
        await Task.WhenAny(stopping, Task.Delay(TimeSpan.FromMilliseconds(300), ct));
        Assert.False(stopping.IsCompleted, "The host stopped before the search had been stored.");

        repository.LetWriteFinish();
        await stopping.WaitAsync(TestPatience.Limit, ct);
        Assert.True(repository.WriteCompleted);
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task A_new_search_on_the_same_connection_cancels_the_previous_one_on_the_server()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = await _api.ConnectAsync(ct);

        await using var first = SearchStream.Start(connection, Request(to: "Hamburg"), ct);
        var firstStarted = await first.NextAsync("started");
        SupplierCall[] firstCalls =
        [
            await _api.Atlas.NextCallAsync(ct),
            await _api.Bravo.NextCallAsync(ct),
            await _api.Charlie.NextCallAsync(ct),
        ];

        // The client starts another search without cancelling the first: the server must do it.
        await using var second = SearchStream.Start(connection, Request(to: "Antwerp"), ct);
        var secondStarted = await second.NextAsync("started");

        foreach (var call in firstCalls)
        {
            await call.WhenCancelledAsync(ct);
        }

        await first.AssertCompletedAsync();

        var firstId = firstStarted.GetProperty("searchId").GetGuid();
        var secondId = secondStarted.GetProperty("searchId").GetGuid();
        Assert.NotEqual(firstId, secondId);
        Assert.Equal(SearchStatus.Cancelled, (await _api.WaitForSearchAsync(search => search.Id == firstId, ct)).Status);

        // The second search is unaffected and runs to completion.
        (await _api.Atlas.NextCallAsync(ct)).Answer(700m);
        (await _api.Bravo.NextCallAsync(ct)).Answer(800m);
        (await _api.Charlie.NextCallAsync(ct)).Answer(900m);

        var seen = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            seen.Add((await second.NextAsync("quote")).GetProperty("searchId").GetGuid());
        }

        // Every item on the second stream belongs to the second search.
        Assert.All(seen, id => Assert.Equal(secondId, id));
        Assert.Equal("completed", (await second.NextAsync("ended")).GetProperty("status").GetString());
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task An_invalid_request_is_rejected_with_a_readable_error_and_leaves_the_running_search_alone()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = await _api.ConnectAsync(ct);
        await using var running = SearchStream.Start(connection, Request(supplierIds: ["atlas"]), ct);
        await running.NextAsync("started");
        var atlas = await _api.Atlas.NextCallAsync(ct);

        await using var invalid = SearchStream.Start(connection, Request(to: "  "), ct);
        var exception = await Assert.ThrowsAsync<HubException>(() => invalid.NextAsync("started"));
        Assert.Contains("To location is required.", exception.Message, StringComparison.Ordinal);

        Assert.False(atlas.IsCancelled);
        atlas.Answer(1000m);
        await running.NextAsync("quote");
        Assert.Equal("completed", (await running.NextAsync("ended")).GetProperty("status").GetString());
    }

    [Fact(Timeout = TestTimeoutMs)]
    public async Task An_unknown_supplier_is_rejected_by_name()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = await _api.ConnectAsync(ct);
        await using var stream = SearchStream.Start(connection, Request(supplierIds: ["atlas", "nobody"]), ct);

        var exception = await Assert.ThrowsAsync<HubException>(() => stream.NextAsync("started"));

        Assert.Contains("nobody", exception.Message, StringComparison.Ordinal);
    }

    private static object Request(string to = "Rotterdam", string[]? supplierIds = null) => new
    {
        fromLocation = "Shanghai",
        toLocation = to,
        fromDate = "2026-12-10",
        toDate = "2026-12-20",
        supplierIds,
    };
}
