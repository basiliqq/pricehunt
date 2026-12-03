using Microsoft.Extensions.Time.Testing;
using PriceHunt.Application.Abstractions;
using PriceHunt.Infrastructure.Suppliers;

namespace PriceHunt.UnitTests.Suppliers;

/// <summary>
/// The simulator has to behave the way the assignment describes: a 0.5 to 5 second delay, a random price,
/// one supplier failing about 30% of the time and one never answering. Time is virtual and randomness is seeded.
/// </summary>
public sealed class SimulatedSupplierClientTests
{
    private static readonly SupplierSimulationOptions Simulation = new();
    private static readonly QuoteRequest Request = new("Shanghai", "Rotterdam", new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 20));

    private readonly FakeTimeProvider _time = new();

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(2026)]
    [InlineData(99_999)]
    public async Task Answers_after_half_a_second_to_five_seconds_with_a_price_in_range(int seed)
    {
        var supplier = Create(new SimulatedSupplierProfile { Id = "atlas", Name = "Atlas Freight" }, seed);

        var call = supplier.GetQuoteAsync(Request, TestContext.Current.CancellationToken);

        _time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.False(call.IsCompleted, "The supplier answered in under half a second.");

        _time.Advance(TimeSpan.FromMilliseconds(4501));
        var quote = await call;

        Assert.InRange(quote.Price, Simulation.MinPrice, Simulation.MaxPrice);
        Assert.Equal(decimal.Round(quote.Price, 2), quote.Price);
    }

    [Fact]
    public async Task Fails_at_about_the_configured_rate()
    {
        const int Calls = 2_000;
        var supplier = Create(new SimulatedSupplierProfile { Id = "falcon", Name = "Falcon Forwarding", FailureRate = 0.3 }, seed: 12345);

        var failures = 0;
        for (var i = 0; i < Calls; i++)
        {
            var call = supplier.GetQuoteAsync(Request, TestContext.Current.CancellationToken);
            _time.Advance(Simulation.MaxDelay);

            try
            {
                await call;
            }
            catch (SupplierException exception)
            {
                Assert.Equal("Falcon Forwarding is temporarily unavailable.", exception.Message);
                failures++;
            }
        }

        Assert.InRange(failures / (double)Calls, 0.27, 0.33);
    }

    [Fact]
    public async Task A_supplier_that_never_responds_stays_silent_until_it_is_cancelled()
    {
        var supplier = Create(new SimulatedSupplierProfile { Id = "granite", Name = "Granite Shipping", NeverResponds = true }, seed: 1);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var call = supplier.GetQuoteAsync(Request, cancellation.Token);

        _time.Advance(TimeSpan.FromDays(1));
        Assert.False(call.IsCompleted);

        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    [Fact]
    public async Task Cancellation_interrupts_a_call_that_is_still_waiting()
    {
        var supplier = Create(new SimulatedSupplierProfile { Id = "atlas", Name = "Atlas Freight" }, seed: 1);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var call = supplier.GetQuoteAsync(Request, cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    [Fact]
    public void The_default_configuration_is_valid()
    {
        var options = new SupplierSimulationOptions { Suppliers = [new SimulatedSupplierProfile { Id = "atlas", Name = "Atlas Freight" }] };

        Assert.Empty(options.Validate());
    }

    [Fact]
    public void An_unusable_configuration_is_reported()
    {
        var options = new SupplierSimulationOptions
        {
            MinDelay = TimeSpan.FromSeconds(5),
            MaxDelay = TimeSpan.FromSeconds(1),
            Suppliers = [new SimulatedSupplierProfile { Id = "falcon", Name = "Falcon Forwarding", FailureRate = 1.5 }],
        };

        Assert.Equal(2, options.Validate().Count());
        Assert.NotEmpty(new SupplierSimulationOptions().Validate());
    }

    [Fact]
    public void Two_suppliers_with_the_same_id_are_reported()
    {
        var options = new SupplierSimulationOptions
        {
            Suppliers =
            [
                new SimulatedSupplierProfile { Id = "atlas", Name = "Atlas Freight" },
                new SimulatedSupplierProfile { Id = "atlas", Name = "Atlas Freight Europe" },
            ],
        };

        Assert.Equal(["Supplier id 'atlas' is configured more than once."], options.Validate());
    }

    private SimulatedSupplierClient Create(SimulatedSupplierProfile profile, int seed) =>
        new(profile, Simulation, _time, new Random(seed));
}
