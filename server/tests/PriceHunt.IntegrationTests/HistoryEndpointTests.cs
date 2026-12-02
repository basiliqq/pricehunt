using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Searches;
using PriceHunt.Domain.Suppliers;
using PriceHunt.IntegrationTests.Infrastructure;

namespace PriceHunt.IntegrationTests;

/// <summary>
/// <c>GET /api/history</c> against a real SQLite database: every filter, every sortable column and paging
/// are translated to SQL, so they are only really tested when a database runs them.
/// </summary>
public sealed class HistoryEndpointTests : IAsyncLifetime
{
    private static readonly Supplier Atlas = new("atlas", "Atlas Freight");
    private static readonly Supplier Bravo = new("bravo", "bravo lines");
    private static readonly Supplier Charlie = new("charlie", "Charlie Cargo");

    private readonly PriceHuntApiFactory _api = new();
    private HttpClient _client = null!;

    /// <summary>
    /// Six supplier responses across three searches:
    /// <list type="bullet">
    /// <item>1 Dec 10:00 UTC, Shanghai to Rotterdam: Atlas 1200.50 in 800 ms, Bravo failed after 1500 ms, Charlie timed out.</item>
    /// <item>2 Dec 23:30 UTC, Ningbo to Hamburg: Atlas 900.00 in 2000 ms, Bravo 1500.00 in 700 ms.</item>
    /// <item>3 Dec 08:00 UTC, antwerp to New York: Charlie 2000.99 in 4999 ms.</item>
    /// </list>
    /// </summary>
    public async ValueTask InitializeAsync()
    {
        _client = _api.CreateClient();
        var repository = _api.Services.GetRequiredService<ISearchRepository>();
        var ct = TestContext.Current.CancellationToken;

        var first = StartSearch("Shanghai", "Rotterdam", new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), Atlas, Bravo, Charlie);
        Quote(first, Atlas, 1200.50m, 800);
        Fail(first, Bravo, 1500);
        first.TimeOut(TimeSpan.FromSeconds(6));
        await repository.AddAsync(first, ct);

        var second = StartSearch("Ningbo", "Hamburg", new DateTimeOffset(2026, 12, 2, 23, 30, 0, TimeSpan.Zero), Atlas, Bravo);
        Quote(second, Bravo, 1500m, 700);
        Quote(second, Atlas, 900m, 2000);
        second.Complete(TimeSpan.FromSeconds(2));
        await repository.AddAsync(second, ct);

        var third = StartSearch("antwerp", "New York", new DateTimeOffset(2026, 12, 3, 8, 0, 0, TimeSpan.Zero), Charlie);
        Quote(third, Charlie, 2000.99m, 4999);
        third.Complete(TimeSpan.FromSeconds(5));
        await repository.AddAsync(third, ct);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Returns_the_newest_responses_first_by_default()
    {
        var page = await GetAsync("/api/history");

        Assert.Equal(6, page.TotalCount);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(6, page.Items.Count);

        var newest = page.Items[0];
        Assert.Equal("charlie", newest.SupplierId);
        Assert.Equal("Charlie Cargo", newest.SupplierName);
        Assert.Equal("antwerp", newest.FromLocation);
        Assert.Equal("New York", newest.ToLocation);
        Assert.Equal("succeeded", newest.Status);
        Assert.Equal(2000.99m, newest.Price);
        Assert.Equal(4999, newest.ResponseTimeMs);
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 8, 0, 4, 999, TimeSpan.Zero), newest.Date);

        Assert.Equal(page.Items.OrderByDescending(item => item.Date).Select(item => item.Id), page.Items.Select(item => item.Id));
    }

    [Fact]
    public async Task Pages_through_the_results_without_overlap()
    {
        var first = await GetAsync("/api/history?pageSize=4&page=1");
        var second = await GetAsync("/api/history?pageSize=4&page=2");
        var beyond = await GetAsync("/api/history?pageSize=4&page=3");

        Assert.Equal(4, first.Items.Count);
        Assert.Equal(2, second.Items.Count);
        Assert.Empty(beyond.Items);
        Assert.All([first, second, beyond], page => Assert.Equal(6, page.TotalCount));
        Assert.Equal(6, first.Items.Concat(second.Items).Select(item => item.Id).Distinct().Count());
    }

    [Fact]
    public async Task Filters_by_date_range_including_the_whole_end_day()
    {
        var page = await GetAsync("/api/history?startDate=2026-12-01&endDate=2026-12-02");

        Assert.Equal(5, page.TotalCount);
        Assert.DoesNotContain(page.Items, item => item.FromLocation == "antwerp");
    }

    [Fact]
    public async Task Interprets_dates_in_the_callers_time_zone()
    {
        // 3 December in UTC holds only the third search...
        var utc = await GetAsync("/api/history?startDate=2026-12-03&endDate=2026-12-03");
        Assert.Equal(1, utc.TotalCount);

        // ...but in Tokyo (UTC+9) 3 December began at 15:00 UTC on the 2nd, which also covers the search made at 23:30 UTC.
        var tokyo = await GetAsync("/api/history?startDate=2026-12-03&endDate=2026-12-03&timeZone=Asia/Tokyo");
        Assert.Equal(3, tokyo.TotalCount);
    }

    [Theory]
    [InlineData("supplierIds=atlas", 2)]
    [InlineData("supplierIds=atlas&supplierIds=charlie", 4)]
    [InlineData("supplierIds=atlas&supplierIds=bravo&supplierIds=charlie", 6)]
    [InlineData("supplierIds=nobody", 0)]
    public async Task Filters_by_one_several_or_all_suppliers(string query, int expected)
    {
        var page = await GetAsync($"/api/history?{query}");

        Assert.Equal(expected, page.TotalCount);
    }

    [Theory]
    [InlineData("fromLocation=SHANG", 3)]
    [InlineData("toLocation=ham", 2)]
    [InlineData("fromLocation=ng", 5)] // shaNGhai (3 rows) and niNGbo (2 rows), but not antwerp
    [InlineData("fromLocation=ningbo&toLocation=rotterdam", 0)]
    [InlineData("fromLocation=%25", 0)] // a literal percent sign, not a wildcard
    [InlineData("fromLocation=_", 0)] // a literal underscore, not "any character"
    public async Task Filters_by_route_with_a_case_insensitive_contains_match(string query, int expected)
    {
        var page = await GetAsync($"/api/history?{query}");

        Assert.Equal(expected, page.TotalCount);
    }

    [Theory]
    [InlineData("status=succeeded", 4)]
    [InlineData("status=failed", 1)]
    [InlineData("status=failed&status=timedOut", 2)]
    public async Task Filters_by_outcome(string query, int expected)
    {
        var page = await GetAsync($"/api/history?{query}");

        Assert.Equal(expected, page.TotalCount);
    }

    [Fact]
    public async Task Combines_filters()
    {
        var page = await GetAsync("/api/history?supplierIds=atlas&supplierIds=bravo&status=succeeded&toLocation=hamburg");

        Assert.Equal(["atlas", "bravo"], page.Items.Select(item => item.SupplierId).Order());
    }

    [Fact]
    public async Task Sorts_by_price_and_keeps_rows_without_a_price_last_in_both_directions()
    {
        var ascending = await GetAsync("/api/history?sortBy=price&sortDirection=asc");
        var descending = await GetAsync("/api/history?sortBy=price&sortDirection=desc");

        Assert.Equal([900m, 1200.50m, 1500m, 2000.99m, null, null], ascending.Items.Select(item => item.Price));
        Assert.Equal([2000.99m, 1500m, 1200.50m, 900m, null, null], descending.Items.Select(item => item.Price));
    }

    [Fact]
    public async Task Sorts_by_supplier_name_ignoring_case()
    {
        var page = await GetAsync("/api/history?sortBy=supplier&sortDirection=asc");

        // "bravo lines" is lower case; a case-sensitive sort would have put it after "Charlie Cargo".
        Assert.Equal(
            ["Atlas Freight", "Atlas Freight", "bravo lines", "bravo lines", "Charlie Cargo", "Charlie Cargo"],
            page.Items.Select(item => item.SupplierName));
    }

    [Fact]
    public async Task Sorts_by_route_ignoring_case()
    {
        var ascending = await GetAsync("/api/history?sortBy=route&sortDirection=asc");
        var descending = await GetAsync("/api/history?sortBy=route&sortDirection=desc");

        Assert.Equal(["antwerp", "Ningbo", "Shanghai"], ascending.Items.Select(item => item.FromLocation).Distinct());
        Assert.Equal(["Shanghai", "Ningbo", "antwerp"], descending.Items.Select(item => item.FromLocation).Distinct());
    }

    [Fact]
    public async Task Sorts_by_response_time()
    {
        var page = await GetAsync("/api/history?sortBy=responseTime&sortDirection=asc");

        Assert.Equal([700, 800, 1500, 2000, 4999, 6000], page.Items.Select(item => item.ResponseTimeMs));
    }

    [Fact]
    public async Task Sorts_by_date_and_by_status()
    {
        var oldestFirst = await GetAsync("/api/history?sortBy=date&sortDirection=asc");
        Assert.Equal("Shanghai", oldestFirst.Items[0].FromLocation);
        Assert.Equal("antwerp", oldestFirst.Items[^1].FromLocation);

        var byStatus = await GetAsync("/api/history?sortBy=status&sortDirection=asc");
        Assert.Equal(
            ["failed", "succeeded", "succeeded", "succeeded", "succeeded", "timedOut"],
            byStatus.Items.Select(item => item.Status));
    }

    [Fact]
    public async Task Rejects_invalid_parameters_with_a_validation_problem()
    {
        var response = await _client.GetAsync(
            "/api/history?pageSize=1000&startDate=2026-12-06&endDate=2026-12-01&timeZone=Nowhere/Land",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var errors = problem.GetProperty("errors");
        Assert.True(errors.TryGetProperty("pageSize", out _));
        Assert.True(errors.TryGetProperty("endDate", out _));
        Assert.True(errors.TryGetProperty("timeZone", out _));
    }

    [Theory]
    [InlineData("page=abc")]
    [InlineData("startDate=yesterday")]
    [InlineData("sortBy=colour")]
    [InlineData("status=maybe")]
    public async Task Rejects_parameters_of_the_wrong_type_with_a_problem(string query)
    {
        var response = await _client.GetAsync($"/api/history?{query}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private static Search StartSearch(string from, string to, DateTimeOffset startedAt, params Supplier[] suppliers) =>
        Search.Start(Guid.CreateVersion7(startedAt), from, to, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 20), suppliers, startedAt);

    private static void Quote(Search search, Supplier supplier, decimal price, int responseTimeMs) =>
        search.RecordQuote(supplier, price, TimeSpan.FromMilliseconds(responseTimeMs), search.StartedAt.AddMilliseconds(responseTimeMs));

    private static void Fail(Search search, Supplier supplier, int responseTimeMs) =>
        search.RecordFailure(
            supplier,
            $"{supplier.Name} is temporarily unavailable.",
            TimeSpan.FromMilliseconds(responseTimeMs),
            search.StartedAt.AddMilliseconds(responseTimeMs));

    private async Task<HistoryPage> GetAsync(string url)
    {
        var page = await _client.GetFromJsonAsync<HistoryPage>(url, JsonSerializerOptions.Web, TestContext.Current.CancellationToken);
        return Assert.IsType<HistoryPage>(page);
    }

    // The JSON contract as a client sees it.
    private sealed record HistoryPage(IReadOnlyList<HistoryItem> Items, int Page, int PageSize, int TotalCount);

    private sealed record HistoryItem(
        long Id,
        Guid SearchId,
        DateTimeOffset Date,
        string FromLocation,
        string ToLocation,
        string SupplierId,
        string SupplierName,
        string Status,
        decimal? Price,
        int ResponseTimeMs);
}
