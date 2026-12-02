using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace PriceHunt.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// Brings the database up to date. On the first run this creates the SQLite file and the whole schema,
    /// so the application needs no setup step.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var contextFactory = services.GetRequiredService<IDbContextFactory<PriceHuntDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        // SQLite creates the file but not the folder it lives in.
        var dataSource = context.Database.GetDbConnection().DataSource;
        if (Path.IsPathRooted(dataSource) && Path.GetDirectoryName(dataSource) is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
        }

        await context.Database.MigrateAsync(cancellationToken);
    }
}
