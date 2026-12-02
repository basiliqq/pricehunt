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

        var filter = _reader.Filter!;
        Assert.Equal(1, filter.Page);
        Assert.Equal(PriceHistoryService.DefaultPageSize, filter.PageSize);
        Assert.Equal(HistorySortField.Date, filter.SortBy);
        Assert.Equal(SortDirection.Desc, filter.SortDirection);
        Assert.Null(filter.From);
        Assert.Null(filter.Until);
        Assert.Empty(filter.SupplierIds);
        Assert.Empty(filter.Statuses);
        Assert.Null(filter.FromLocation);
        Assert.Null(filter.ToLocation);
    }

    [Fact]
    public async Task Dates_are_interpreted_in_the_requested_time_zone()
    {
        var query = new PriceHistoryQuery
        {
            StartDate = new DateOnly(2026, 7, 1),
            EndDate = new DateOnly(2026, 7, 1),
            TimeZone = "Asia/Tokyo", // UTC+9, no daylight saving
        };

        await _service.GetAsync(query, TestContext.Current.CancellationToken);

        Assert.Equal(new DateTimeOffset(2026, 6, 30, 15, 0, 0, TimeSpan.Zero), _reader.Filter!.From);
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 15, 0, 0, TimeSpan.Zero), _reader.Filter.Until);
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

        var filter = _reader.Filter!;
        Assert.Equal("Shanghai", filter.FromLocation);
        Assert.Null(filter.ToLocation);
        Assert.Equal(["atlas", "delta"], filter.SupplierIds);
        Assert.Equal([SupplierResponseStatus.Failed], filter.Statuses);
    }

    [Theory]
    [InlineData(0, 20, "page")]
    [InlineData(-3, 20, "page")]
    [InlineData(1, 0, "pageSize")]
    [InlineData(1, 101, "pageSize")]
    public async Task Rejects_paging_outside_the_allowed_range(int page, int pageSize, string field)
    {
        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _service.GetAsync(new PriceHistoryQuery { Page = page, PageSize = pageSize }, TestContext.Current.CancellationToken));

        Assert.Contains(field, exception.Errors.Keys);
        Assert.Null(_reader.Filter);
    }

    [Fact]
    public async Task Rejects_a_range_that_ends_before_it_starts()
    {
        var query = new PriceHistoryQuery { StartDate = new DateOnly(2026, 12, 5), EndDate = new DateOnly(2026, 12, 1) };

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _service.GetAsync(query, TestContext.Current.CancellationToken));

        Assert.Contains("endDate", exception.Errors.Keys);
    }

    [Fact]
    public async Task Rejects_an_unknown_time_zone()
    {
        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _service.GetAsync(new PriceHistoryQuery { TimeZone = "Mars/Olympus_Mons" }, TestContext.Current.CancellationToken));

        Assert.Contains("timeZone", exception.Errors.Keys);
    }

    [Fact]
    public async Task Rejects_dates_outside_the_supported_range()
    {
        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => _service.GetAsync(new PriceHistoryQuery { EndDate = DateOnly.MaxValue }, TestContext.Current.CancellationToken));

        Assert.Contains("endDate", exception.Errors.Keys);
    }

    private sealed class CapturingReader : IPriceHistoryReader
    {
        public PriceHistoryFilter? Filter { get; private set; }

        public Task<PagedResult<PriceHistoryItem>> GetPageAsync(PriceHistoryFilter filter, CancellationToken cancellationToken)
        {
            Filter = filter;
            return Task.FromResult(new PagedResult<PriceHistoryItem>([], filter.Page, filter.PageSize, TotalCount: 0));
        }
    }
}
