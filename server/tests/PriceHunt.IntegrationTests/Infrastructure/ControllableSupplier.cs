using System.Threading.Channels;
using PriceHunt.Application.Abstractions;
using PriceHunt.Domain.Suppliers;

namespace PriceHunt.IntegrationTests.Infrastructure;

/// <summary>
/// A supplier whose every call is handed to the test, which then decides when and how it ends.
/// Replaces the randomised simulators so that the API can be tested deterministically and without waiting.
/// </summary>
internal sealed class ControllableSupplier(string id, string name) : ISupplierClient
{
    private readonly Channel<SupplierCall> _calls = Channel.CreateUnbounded<SupplierCall>();

    public Supplier Supplier { get; } = new(id, name);

    public Task<SupplierQuote> GetQuoteAsync(QuoteRequest request, CancellationToken cancellationToken)
    {
        var call = new SupplierCall(request, cancellationToken);
        _calls.Writer.TryWrite(call);
        return call.Result;
    }

    /// <summary>Waits until the API calls this supplier and returns a handle to that call.</summary>
    public async Task<SupplierCall> NextCallAsync(CancellationToken cancellationToken) =>
        await _calls.Reader.ReadAsync(cancellationToken).AsTask().WaitAsync(TestPatience.Limit, cancellationToken);
}

/// <summary>One call the API made to a supplier.</summary>
internal sealed class SupplierCall
{
    private readonly TaskCompletionSource<SupplierQuote> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public SupplierCall(QuoteRequest request, CancellationToken cancellationToken)
    {
        Request = request;
        Result = _answer.Task.WaitAsync(cancellationToken);
        cancellationToken.Register(() => _cancelled.TrySetResult());
    }

    public QuoteRequest Request { get; }

    public Task<SupplierQuote> Result { get; }

    /// <summary>Completes when the API cancels this call; fails the test if that does not happen in time.</summary>
    public Task WhenCancelledAsync(CancellationToken cancellationToken) =>
        _cancelled.Task.WaitAsync(TestPatience.Limit, cancellationToken);

    public bool IsCancelled => _cancelled.Task.IsCompleted;

    public void Answer(decimal price) => _answer.TrySetResult(new SupplierQuote(price));

    public void Fail(string message) => _answer.TrySetException(new SupplierException(message));
}
