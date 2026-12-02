using PriceHunt.Application.Common;
using PriceHunt.Application.Searching;
using PriceHunt.Application.Suppliers;
using PriceHunt.UnitTests.TestDoubles;

namespace PriceHunt.UnitTests.Searching;

public sealed class SearchPlannerTests
{
    private readonly SupplierRegistry _registry = new([new ScriptedSupplier("a"), new ScriptedSupplier("b"), new ScriptedSupplier("c")]);

    [Fact]
    public void Selects_every_supplier_when_no_list_is_given()
    {
        var plan = SearchPlanner.Plan(Valid(), _registry);

        Assert.Equal(["a", "b", "c"], plan.Suppliers.Select(client => client.Supplier.Id));
    }

    [Fact]
    public void Keeps_the_requested_suppliers_and_ignores_duplicates()
    {
        var plan = SearchPlanner.Plan(Valid() with { SupplierIds = ["c", "a", "c"] }, _registry);

        Assert.Equal(["c", "a"], plan.Suppliers.Select(client => client.Supplier.Id));
    }

    [Fact]
    public void Trims_locations()
    {
        var plan = SearchPlanner.Plan(Valid() with { FromLocation = "  Shanghai ", ToLocation = "Rotterdam  " }, _registry);

        Assert.Equal("Shanghai", plan.FromLocation);
        Assert.Equal("Rotterdam", plan.ToLocation);
    }

    [Fact]
    public void Allows_a_single_day_window()
    {
        var day = new DateOnly(2026, 12, 10);

        var plan = SearchPlanner.Plan(Valid() with { FromDate = day, ToDate = day }, _registry);

        Assert.Equal(day, plan.ToDate);
    }

    [Fact]
    public void Reports_every_problem_at_once()
    {
        var exception = Assert.Throws<ValidationException>(() => SearchPlanner.Plan(new SearchCriteria(), _registry));

        Assert.Equal(
            ["fromDate", "fromLocation", "toDate", "toLocation"],
            exception.Errors.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Shanghai", "shanghai")]
    [InlineData("Shanghai", " Shanghai ")]
    public void Rejects_a_route_that_goes_nowhere(string from, string to)
    {
        var exception = Assert.Throws<ValidationException>(
            () => SearchPlanner.Plan(Valid() with { FromLocation = from, ToLocation = to }, _registry));

        Assert.Contains("toLocation", exception.Errors.Keys);
    }

    [Fact]
    public void Rejects_a_location_that_is_too_long()
    {
        var exception = Assert.Throws<ValidationException>(
            () => SearchPlanner.Plan(Valid() with { FromLocation = new string('x', 101) }, _registry));

        Assert.Contains("fromLocation", exception.Errors.Keys);
    }

    [Fact]
    public void Rejects_a_window_that_ends_before_it_starts()
    {
        var criteria = Valid() with { FromDate = new DateOnly(2026, 12, 20), ToDate = new DateOnly(2026, 12, 10) };

        var exception = Assert.Throws<ValidationException>(() => SearchPlanner.Plan(criteria, _registry));

        Assert.Contains("toDate", exception.Errors.Keys);
    }

    [Fact]
    public void Rejects_an_explicitly_empty_supplier_list()
    {
        var exception = Assert.Throws<ValidationException>(
            () => SearchPlanner.Plan(Valid() with { SupplierIds = [] }, _registry));

        Assert.Contains("supplierIds", exception.Errors.Keys);
    }

    [Fact]
    public void Rejects_unknown_suppliers_and_names_them()
    {
        var exception = Assert.Throws<ValidationException>(
            () => SearchPlanner.Plan(Valid() with { SupplierIds = ["a", "nope"] }, _registry));

        Assert.Contains("nope", Assert.Single(exception.Errors["supplierIds"]), StringComparison.Ordinal);
    }

    private static SearchCriteria Valid() => new()
    {
        FromLocation = "Shanghai",
        ToLocation = "Rotterdam",
        FromDate = new DateOnly(2026, 12, 10),
        ToDate = new DateOnly(2026, 12, 20),
    };
}
