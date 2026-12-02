using Microsoft.EntityFrameworkCore;
using PriceHunt.Domain.Searches;
using PriceHunt.Infrastructure.Persistence.Converters;

namespace PriceHunt.Infrastructure.Persistence;

internal sealed class PriceHuntDbContext(DbContextOptions<PriceHuntDbContext> options) : DbContext(options)
{
    public DbSet<Search> Searches => Set<Search>();

    public DbSet<SupplierResponse> SupplierResponses => Set<SupplierResponse>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PriceHuntDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Model-wide storage rules, so that no entity configuration can forget them.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UnixMillisecondsConverter>();
        configurationBuilder.Properties<decimal>().HaveConversion<CentsConverter>();

        // Enums as text: rows stay readable in any SQLite browser, and reordering enum members cannot corrupt data.
        configurationBuilder.Properties<SearchStatus>().HaveConversion<string>().HaveMaxLength(16);
        configurationBuilder.Properties<SupplierResponseStatus>().HaveConversion<string>().HaveMaxLength(16);
    }
}
