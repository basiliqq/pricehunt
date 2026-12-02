using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PriceHunt.Application.History;
using PriceHunt.Application.Searching;
using PriceHunt.Application.Suppliers;

namespace PriceHunt.Application;

public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Registers the use cases. The services are stateless and depend only on singletons, so they are singletons
    /// themselves: nothing is allocated per request.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SearchOptions>()
            .Bind(configuration.GetSection(SearchOptions.SectionName))
            .Validate(options => options.MaxDuration > TimeSpan.Zero, "Search:MaxDuration must be greater than zero.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<ISupplierRegistry, SupplierRegistry>();
        services.AddSingleton<IPriceSearchService, PriceSearchService>();
        services.AddSingleton<IPriceHistoryService, PriceHistoryService>();

        return services;
    }
}
