using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Suppliers;

namespace PriceHunt.UnitTests.TestDoubles;

/// <summary>
/// A supplier that answers exactly when the test tells it to, so that ordering, timing and cancellation
/// can be asserted without any real waiting.
/// </summary>
internal sealed class ScriptedSupplier(string id) : ISupplierClient
{
    private readonly TaskCompletionSource<SupplierQuote> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Supplier Supplier { get; } = new(id, $"Supplier {id.ToUpperInvariant()}");

    /// <summary>Behaves like a badly written adapter that never looks at its cancellation token.</summary>
    public bool IgnoresCancellation { get; init; }

    public bool WasCalled { get; private set; }

    public QuoteRequest? ReceivedRequest { get; private set; }

    public CancellationToken ReceivedToken { get; private set; }

    public Task<SupplierQuote> GetQuoteAsync(QuoteRequest request, CancellationToken cancellationToken)
    {
        WasCalled = true;
        ReceivedRequest = request;
        ReceivedToken = cancellationToken;

        return IgnoresCancellation ? _answer.Task : _answer.Task.WaitAsync(cancellationToken);
    }

    public void Answer(decimal price) => _answer.SetResult(new SupplierQuote(price));

    public void Fail(Exception exception) => _answer.SetException(exception);
}
