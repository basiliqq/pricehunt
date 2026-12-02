using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PriceHunt.Domain.Searches;

namespace PriceHunt.Infrastructure.Persistence.Configurations;

internal sealed class SupplierResponseConfiguration : IEntityTypeConfiguration<SupplierResponse>
{
    public void Configure(EntityTypeBuilder<SupplierResponse> builder)
    {
        builder.ToTable("SupplierResponses", table => table.HasCheckConstraint(
            "CK_SupplierResponses_Price_OnlyWhenSucceeded",
            """("Status" = 'Succeeded') = ("Price" IS NOT NULL)"""));

        builder.HasKey(response => response.Id);
        builder.Property(response => response.Id).ValueGeneratedOnAdd();

        builder.Property(response => response.SupplierId).HasMaxLength(64);

        builder.Property(response => response.SupplierName)
            .HasMaxLength(128)
            .UseCollation(SqliteCollations.CaseInsensitive);

        builder.Property(response => response.Status);
        builder.Property(response => response.Price);
        builder.Property(response => response.ResponseTimeMs);
        builder.Property(response => response.RespondedAt);
        builder.Property(response => response.Error).HasMaxLength(SupplierResponse.MaxErrorLength);

        // One answer per supplier per search. Its leading column also serves the foreign key.
        builder.HasIndex(response => new { response.SearchId, response.SupplierId }).IsUnique();

        // History is read by date range, usually narrowed to a few suppliers, newest first.
        builder.HasIndex(response => response.RespondedAt);
        builder.HasIndex(response => new { response.SupplierId, response.RespondedAt });
    }
}
