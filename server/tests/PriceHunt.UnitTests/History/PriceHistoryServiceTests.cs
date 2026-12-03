using PriceHunt.Application.Abstractions;
using PriceHunt.Application.Common;
using PriceHunt.Application.History;
using PriceHunt.Domain.Searches;

namespace PriceHunt.UnitTests.History;

public sealed class PriceHistoryServiceTests
{
    private readonly CapturingReader _reader = new();
    private readonly PriceHistoryService _service;

    public PriceHistoryServiceTests() => _service = new PriceHistoryService(_reader);

    [Fact]
    public async Task An_empty_query_means_the_first_page_of_everything_newest_first()
    {
        await _service.GetAsync(new PriceHistoryQuery(), TestContext.Current.CancellationToken);

        var query = _reader.Query!;
        Assert.Equal(1, query.Page);
        Assert.Equal(PriceHistoryQuery.DefaultPageSize, query.PageSize);
        Assert.Equal(HistorySortField.Date, query.SortBy);
        Assert.Equal(SortDirection.Desc, query.SortDirection);
        Assert.Null(query.From);
        Assert.Null(query.Until);
        Assert.Empty(query.SupplierIds);
        Assert.Empty(query.Statuses);
        Assert.Null(query.FromLocation);
        Assert.Null(query.ToLocation);
    }

    [Fact]
    public async Task Passes_the_period_on_exactly_as_it_was_asked_for()
    {
        // 1 July as someone in Tokyo (UTC+9) sees it.
        var from = new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.FromHours(9));
        var until = new DateTimeOffset(2026, 7, 2, 0, 0, 0, TimeSpan.FromHours(9));

        await _service.GetAsync(new PriceHistoryQuery { From = from, Until = until }, TestContext.Current.CancellationToken);

        Assert.Equal(new DateTimeOffset(2026, 6, 30, 15, 0, 0, TimeSpan.Zero), _reader.Query!.From);
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 15, 0, 0, TimeSpan.Zero), _reader.Query.Until);
    }

    [Fact]
    public async Task A_period_may_be_open_at_either_end_or_empty()
    {
        var instant = new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

        await _service.GetAsync(new PriceHistoryQuery { Until = instant }, TestContext.Current.CancellationToken);
        Assert.Null(_reader.Query!.From);
        Assert.Equal(instant, _reader.Query.Until);

        await _service.GetAsync(new PriceHistoryQuery { From = instant, Until = instant }, TestContext.Current.CancellationToken);
        Assert.Equal(instant, _reader.Query!.From);
        Assert.Equal(instant, _reader.Query.Until);
    }

    [Fact]
    public async Task Normalises_text_and_list_filters()
    {
        var query = new PriceHistoryQuery
        {
            FromLocation = "  Shanghai ",
            ToLocation = "   ",
            SupplierIds = ["atlas", "atlas", " ", "delta"],
            Statuses = [SupplierResponseStatus.Failed, SupplierResponseStatus.Failed],
        };

        await _service.GetAsync(query, TestContext.Current.CancellationToken);

        var tidied = _reader.Query!;
        Assert.Equal("Shanghai", tidied.FromLocation);
        Assert.Null(tidied.ToLocation);
        Assert.Equal(["atlas", "delta"], tidied.SupplierIds);
        Assert.Equal([SupplierResponseStatus.Failed], tidied.Statuses);
    }

    [Fact]
    public async Task Passes_sorting_and_paging_on_as_they_were_asked_for()
    {
        var query = new PriceHistoryQuery
        {
            Page = 3,
            PageSize = 50,
            SortBy = HistorySortField.Price,
            SortDirection = SortDirection.Asc,
        };

        await _service.GetAsync(query, TestContext.Current.CancellationToken);

        var passedOn = _reader.Query!;
        Assert.Equal(3, passedOn.Page);
        Assert.Equal(50, passedOn.PageSize);
        Assert.Equal(HistorySortField.Price, passedOn.SortBy);
        Assert.Equal(SortDirection.Asc, passedOn.SortDirection);
    }

    [Theory]
    [InlineData(0, 20, "page")]
    [InlineData(-3, 20, "page")]
    [InlineData(100_001, 20, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, 101, "pageSize")]
    public async Task Rejects_paging_outside_the_allowed_range(int page, int pageSize, string field)
    {
        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _service.GetAsync(new PriceHistoryQuery { Page = page, PageSize = pageSize }, TestContext.Current.CancellationToken));

        Assert.Contains(field, exception.Errors.Keys);
        Assert.Null(_reader.Query);
    }

    [Fact]
    public async Task Rejects_a_period_that_ends_before_it_starts()
    {
        var query = new PriceHistoryQuery
        {
            From = new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero),
            Until = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
        };

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _service.GetAsync(query, TestContext.Current.CancellationToken));

        Assert.Contains("until", exception.Errors.Keys);
        Assert.Null(_reader.Query);
    }

    [Fact]
    public async Task Compares_the_ends_of_a_period_as_instants_not_as_clock_readings()
    {
        // 01:00 at UTC+9 reads later on the clock than 00:30 at UTC, but happens eight and a half hours earlier.
        var query = new PriceHistoryQuery
        {
            From = new DateTimeOffset(2026, 12, 1, 0, 30, 0, TimeSpan.Zero),
            Until = new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.FromHours(9)),
        };

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _service.GetAsync(query, TestContext.Current.CancellationToken));

        Assert.Contains("until", exception.Errors.Keys);
    }

    private sealed class CapturingReader : IPriceHistoryReader
    {
        public PriceHistoryQuery? Query { get; private set; }

        public Task<PagedResult<PriceHistoryItem>> GetPageAsync(PriceHistoryQuery query, CancellationToken cancellationToken)
        {
            Query = query;
            return Task.FromResult(new PagedResult<PriceHistoryItem>([], query.Page, query.PageSize, TotalCount: 0));
        }
    }
}
