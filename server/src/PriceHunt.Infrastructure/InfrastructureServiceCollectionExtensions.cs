using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PriceHunt.Application.Abstractions;
using PriceHunt.Infrastructure.Persistence;
using PriceHunt.Infrastructure.Suppliers;

namespace PriceHunt.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public const string ConnectionStringName = "PriceHunt";

    private const string DefaultConnectionString = "Data Source=App_Data/pricehunt.db";

    /// <summary>Registers the adapters behind the application's ports: persistence and the supplier integrations.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="contentRootPath">Folder a relative database path is resolved against.</param>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string contentRootPath)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return services
            .AddPersistence(contentRootPath)
            .AddSimulatedSuppliers(configuration);
    }

    private static IServiceCollection AddPersistence(this IServiceCollection services, string contentRootPath)
    {
        // A pooled factory hands out short-lived contexts cheaply. The repositories are singletons and create
        // a context per operation, so no DbContext ever lives as long as a streaming search does.
        services.AddPooledDbContextFactory<PriceHuntDbContext>((provider, options) =>
            options.UseSqlite(ResolveConnectionString(provider.GetRequiredService<IConfiguration>(), contentRootPath)));

        services.AddSingleton<ISearchRepository, SearchRepository>();
        services.AddSingleton<IPriceHistoryReader, PriceHistoryReader>();

        return services;
    }

    private static IServiceCollection AddSimulatedSuppliers(this IServiceCollection services, IConfiguration configuration)
    {
        var simulation = configuration.GetSection(SupplierSimulationOptions.SectionName).Get<SupplierSimulationOptions>()
            ?? new SupplierSimulationOptions();

        var problems = simulation.Validate().ToArray();
        if (problems.Length > 0)
        {
            // Fail at startup, not on the first search.
            throw new InvalidOperationException(
                $"The '{SupplierSimulationOptions.SectionName}' configuration is invalid. {string.Join(' ', problems)}");
        }

        foreach (var profile in simulation.Suppliers)
        {
            services.AddSingleton<ISupplierClient>(provider => new SimulatedSupplierClient(
                profile,
                simulation,
                provider.GetRequiredService<TimeProvider>(),
                Random.Shared));
        }

        return services;
    }

    private static string ResolveConnectionString(IConfiguration configuration, string contentRootPath)
    {
        var builder = new SqliteConnectionStringBuilder(
            configuration.GetConnectionString(ConnectionStringName) ?? DefaultConnectionString);

        var isFile = builder.Mode != SqliteOpenMode.Memory
            && !string.Equals(builder.DataSource, ":memory:", StringComparison.OrdinalIgnoreCase);

        // A relative path would depend on the folder the process happens to start in. Anchor it to the content root.
        if (isFile && !Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.GetFullPath(builder.DataSource, contentRootPath);
        }

        return builder.ToString();
    }
}
