using PriceHunt.Domain.Searches;
using PriceHunt.Domain.Suppliers;

namespace PriceHunt.UnitTests.Domain;

public sealed class SearchTests
{
    private static readonly Supplier Atlas = new("atlas", "Atlas Freight");
    private static readonly Supplier Delta = new("delta", "Delta Maritime");
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_new_search_is_in_progress_and_waits_for_every_selected_supplier()
    {
        var search = Start(Atlas, Delta);

        Assert.Equal(SearchStatus.InProgress, search.Status);
        Assert.True(search.IsAwaitingSuppliers);
        Assert.Equal(["atlas", "delta"], search.SupplierIds);
        Assert.Empty(search.Responses);
    }

    [Fact]
    public void Requires_at_least_one_supplier()
    {
        Assert.Throws<ArgumentException>(() => Start());
    }

    [Fact]
    public void Rejects_the_same_supplier_twice()
    {
        Assert.Throws<ArgumentException>(() => Start(Atlas, Atlas));
    }

    [Fact]
    public void Rejects_a_window_that_ends_before_it_starts()
    {
        Assert.Throws<ArgumentException>(() => Search.Start(
            Guid.NewGuid(), "Shanghai", "Rotterdam", new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 10), [Atlas], StartedAt));
    }

    [Fact]
    public void Records_a_quote_rounded_to_cents()
    {
        var search = Start(Atlas);

        var response = search.RecordQuote(Atlas, 1234.5678m, TimeSpan.FromMilliseconds(812.4), StartedAt.AddSeconds(1));

        Assert.Equal(SupplierResponseStatus.Succeeded, response.Status);
        Assert.Equal(1234.57m, response.Price);
        Assert.Equal(812, response.ResponseTimeMs);
        Assert.Equal(search.Id, response.SearchId);
        Assert.Equal("Atlas Freight", response.SupplierName);
        Assert.False(search.IsAwaitingSuppliers);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.004)] // rounds to nothing
    public void Rejects_an_amount_that_is_not_a_price(double amount)
    {
        var search = Start(Atlas);

        Assert.Throws<ArgumentOutOfRangeException>(() => search.RecordQuote(Atlas, (decimal)amount, TimeSpan.Zero, StartedAt));
        Assert.True(search.IsAwaitingSuppliers);
    }

    [Fact]
    public void Records_a_failure_without_a_price()
    {
        var search = Start(Atlas);

        var response = search.RecordFailure(Atlas, "Service unavailable", TimeSpan.FromSeconds(2), StartedAt.AddSeconds(2));

        Assert.Equal(SupplierResponseStatus.Failed, response.Status);
        Assert.Null(response.Price);
        Assert.Equal("Service unavailable", response.Error);
        Assert.Equal(1, search.RespondedCount);
    }

    [Fact]
    public void Truncates_an_overlong_error()
    {
        var search = Start(Atlas);

        var response = search.RecordFailure(Atlas, new string('e', 2000), TimeSpan.Zero, StartedAt);

        Assert.Equal(SupplierResponse.MaxErrorLength, response.Error!.Length);
    }

    [Fact]
    public void A_supplier_answers_at_most_once()
    {
        var search = Start(Atlas, Delta);
        search.RecordQuote(Atlas, 100m, TimeSpan.Zero, StartedAt);

        Assert.Throws<InvalidOperationException>(() => search.RecordQuote(Atlas, 90m, TimeSpan.Zero, StartedAt));
    }

    [Fact]
    public void Only_selected_suppliers_can_answer()
    {
        var search = Start(Atlas);

        Assert.Throws<InvalidOperationException>(() => search.RecordQuote(Delta, 100m, TimeSpan.Zero, StartedAt));
    }

    [Fact]
    public void Completes_only_when_everyone_has_answered()
    {
        var search = Start(Atlas, Delta);
        search.RecordQuote(Atlas, 100m, TimeSpan.Zero, StartedAt);

        Assert.Throws<InvalidOperationException>(() => search.Complete(TimeSpan.FromSeconds(1)));

        search.RecordFailure(Delta, "down", TimeSpan.Zero, StartedAt);
        search.Complete(TimeSpan.FromSeconds(1));

        Assert.Equal(SearchStatus.Completed, search.Status);
        Assert.Equal(1000, search.DurationMs);
    }

    [Fact]
    public void Timing_out_records_the_silent_suppliers()
    {
        var search = Start(Atlas, Delta);
        search.RecordQuote(Atlas, 100m, TimeSpan.FromSeconds(1), StartedAt.AddSeconds(1));

        search.TimeOut(TimeSpan.FromSeconds(6));

        Assert.Equal(SearchStatus.TimedOut, search.Status);
        Assert.False(search.IsAwaitingSuppliers);
        var silent = Assert.Single(search.Responses, response => response.SupplierId == "delta");
        Assert.Equal(SupplierResponseStatus.TimedOut, silent.Status);
        Assert.Equal(6000, silent.ResponseTimeMs);
        Assert.Equal(StartedAt.AddSeconds(6), silent.RespondedAt);

        // A supplier that never answered does not count as having responded.
        Assert.Equal(1, search.RespondedCount);
    }

    [Fact]
    public void Cancelling_keeps_what_arrived_and_records_nothing_for_the_rest()
    {
        var search = Start(Atlas, Delta);
        search.RecordQuote(Atlas, 100m, TimeSpan.FromSeconds(1), StartedAt.AddSeconds(1));

        search.Cancel(TimeSpan.FromSeconds(2));

        Assert.Equal(SearchStatus.Cancelled, search.Status);
        Assert.Equal(["atlas"], search.Responses.Select(response => response.SupplierId));
    }

    [Fact]
    public void Nothing_changes_after_a_search_has_finished()
    {
        var search = Start(Atlas, Delta);
        search.Cancel(TimeSpan.FromSeconds(1));

        Assert.Throws<InvalidOperationException>(() => search.RecordQuote(Atlas, 100m, TimeSpan.Zero, StartedAt));
        Assert.Throws<InvalidOperationException>(() => search.TimeOut(TimeSpan.FromSeconds(6)));
        Assert.Throws<InvalidOperationException>(() => search.Cancel(TimeSpan.FromSeconds(6)));
    }

    private static Search Start(params Supplier[] suppliers) =>
        Search.Start(
            Guid.NewGuid(), "Shanghai", "Rotterdam", new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 20), suppliers, StartedAt);
}
