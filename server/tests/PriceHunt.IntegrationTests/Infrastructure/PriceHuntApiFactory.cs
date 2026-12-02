using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PriceHunt.Api.Hubs;
using PriceHunt.Application.Abstractions;
using PriceHunt.Application.Searching;
using PriceHunt.Domain.Searches;
using PriceHunt.Infrastructure;
using PriceHunt.Infrastructure.Persistence;

namespace PriceHunt.IntegrationTests.Infrastructure;

/// <summary>
/// The real application, hosted in memory: the real pipeline, hub, EF Core model and migrations against a
/// throw-away SQLite file. Only the suppliers are replaced, with ones the test controls.
/// </summary>
internal sealed class PriceHuntApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"pricehunt-test-{Guid.NewGuid():N}.db");

    public ControllableSupplier Atlas { get; } = new("atlas", "Atlas Freight");

    public ControllableSupplier Bravo { get; } = new("bravo", "bravo lines");

    public ControllableSupplier Charlie { get; } = new("charlie", "Charlie Cargo");

    /// <summary>Long enough that no test reaches it by accident; tests about the deadline shorten it.</summary>
    public TimeSpan MaxDuration { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Replaces the SQLite repository, for the tests that need to control when a search is written.</summary>
    public ISearchRepository? Repository { get; init; }

    /// <summary>A SignalR client talking real WebSockets to the in-memory server: no ports, no network.</summary>
    public async Task<HubConnection> ConnectAsync(CancellationToken cancellationToken)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, SearchHub.Route), options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.WebSocketFactory = async (context, token) =>
                    await Server.CreateWebSocketClient().ConnectAsync(context.Uri, token);
            })
            .Build();

        await connection.StartAsync(cancellationToken);
        return connection;
    }

    /// <summary>Polls the database until a stored search satisfies <paramref name="condition"/>.</summary>
    public async Task<Search> WaitForSearchAsync(Func<Search, bool> condition, CancellationToken cancellationToken)
    {
        var contextFactory = Services.GetRequiredService<IDbContextFactory<PriceHuntDbContext>>();
        var deadline = DateTime.UtcNow + TestPatience.Limit;

        while (true)
        {
            await using (var context = await contextFactory.CreateDbContextAsync(cancellationToken))
            {
                var searches = await context.Searches.Include(search => search.Responses).AsNoTracking().ToListAsync(cancellationToken);
                if (searches.FirstOrDefault(condition) is { } match)
                {
                    return match;
                }
            }

            Assert.True(DateTime.UtcNow < deadline, "No stored search matched the condition in time.");
            await Task.Delay(TimeSpan.FromMilliseconds(25), cancellationToken);
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        // Pooled connections keep the file open on Windows.
        SqliteConnection.ClearAllPools();

        foreach (var file in new[] { _databasePath, $"{_databasePath}-wal", $"{_databasePath}-shm" })
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                // A leftover temp file is not worth failing a test over.
            }
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            $"ConnectionStrings:{InfrastructureServiceCollectionExtensions.ConnectionStringName}",
            $"Data Source={_databasePath}");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISupplierClient>();
            services.AddSingleton<ISupplierClient>(Atlas);
            services.AddSingleton<ISupplierClient>(Bravo);
            services.AddSingleton<ISupplierClient>(Charlie);

            services.Configure<SearchOptions>(options => options.MaxDuration = MaxDuration);

            if (Repository is not null)
            {
                services.RemoveAll<ISearchRepository>();
                services.AddSingleton(Repository);
            }
        });
    }
}
