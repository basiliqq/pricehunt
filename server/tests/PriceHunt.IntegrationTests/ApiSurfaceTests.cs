using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PriceHunt.IntegrationTests.Infrastructure;

namespace PriceHunt.IntegrationTests;

public sealed class ApiSurfaceTests : IAsyncDisposable
{
    private readonly PriceHuntApiFactory _api = new();

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    [Fact]
    public async Task Lists_the_suppliers_that_can_be_searched()
    {
        using var client = _api.CreateClient();

        var suppliers = await client.GetFromJsonAsync<JsonElement>("/api/suppliers", TestContext.Current.CancellationToken);

        Assert.Equal(
            [("atlas", "Atlas Freight"), ("bravo", "bravo lines"), ("charlie", "Charlie Cargo")],
            suppliers.EnumerateArray().Select(supplier =>
                (supplier.GetProperty("id").GetString()!, supplier.GetProperty("name").GetString()!)));
    }

    [Fact]
    public async Task Reports_healthy()
    {
        using var client = _api.CreateClient();

        var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Publishes_an_openapi_document_that_describes_the_rest_endpoints()
    {
        using var client = _api.CreateClient();

        var document = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", TestContext.Current.CancellationToken);

        var paths = document.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/suppliers", out _));
        Assert.True(paths.TryGetProperty("/api/history", out _));
    }

    [Fact]
    public async Task Creates_the_database_schema_on_first_start()
    {
        // The factory points the application at a database file that does not exist yet.
        using var client = _api.CreateClient();

        var response = await client.GetAsync("/api/history", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
