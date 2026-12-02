using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;

namespace PriceHunt.IntegrationTests.Infrastructure;

/// <summary>
/// Reads the hub's search stream one item at a time, as raw JSON, so that the tests assert the wire contract
/// the Angular client depends on rather than server-side types.
/// </summary>
internal sealed class SearchStream : IAsyncDisposable
{
    private readonly IAsyncEnumerator<JsonElement> _items;

    private SearchStream(IAsyncEnumerator<JsonElement> items) => _items = items;

    public static SearchStream Start(HubConnection connection, object request, CancellationToken cancellationToken) =>
        new(connection.StreamAsync<JsonElement>("Search", request, cancellationToken).GetAsyncEnumerator(CancellationToken.None));

    /// <summary>Reads the next item and checks its <c>type</c>.</summary>
    public async Task<JsonElement> NextAsync(string expectedType)
    {
        Assert.True(await MoveNextAsync(), $"The stream ended while a '{expectedType}' item was expected.");
        Assert.Equal(expectedType, _items.Current.GetProperty("type").GetString());
        return _items.Current;
    }

    /// <summary>Asserts that the server has completed the stream without sending anything else.</summary>
    public async Task AssertCompletedAsync() =>
        Assert.False(await MoveNextAsync(), "The stream was expected to be complete.");

    public ValueTask DisposeAsync() => _items.DisposeAsync();

    private Task<bool> MoveNextAsync() => _items.MoveNextAsync().AsTask().WaitAsync(TestPatience.Limit);
}
