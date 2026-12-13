using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;

namespace SalesFlow.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        EntityConfiguration.ConfigureTenantEntity(builder);

        builder.Property(x => x.Sku).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Type).HasConversion<int>().HasDefaultValue(ProductType.Unknown).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.Category).HasMaxLength(120);
        builder.Property(x => x.Barcode).HasMaxLength(64);
        builder.Property(x => x.Brand).HasMaxLength(120);
        builder.Property(x => x.Unit).HasMaxLength(40);
        builder.Property(x => x.Supplier).HasMaxLength(200);
        builder.Property(x => x.ImageUrl).HasMaxLength(1000);
        builder.Property(x => x.CostPrice).HasPrecision(18, 2);
        builder.Property(x => x.UnitPrice).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();

        builder.Property(x => x.TrackInventory).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.StockQuantity).HasPrecision(18, 3).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.MinimumStock).HasPrecision(18, 3).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.InventoryVersion).HasDefaultValue(Guid.Empty).IsConcurrencyToken().IsRequired();

        builder.HasAlternateKey(x => new { x.TenantId, x.Id });

        builder.HasIndex(x => new { x.TenantId, x.Sku }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.Name });
        builder.HasIndex(x => new { x.TenantId, x.Type });
        builder.HasIndex(x => new { x.TenantId, x.Category });
        builder.HasIndex(x => new { x.TenantId, x.Barcode });
        builder.HasIndex(x => new { x.TenantId, x.IsActive });
        builder.HasIndex(x => new { x.TenantId, x.TrackInventory });
    }
}