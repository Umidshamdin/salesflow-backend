using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;

namespace SalesFlow.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        EntityConfiguration.ConfigureTenantEntity(builder);

        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Type).HasConversion<int>().HasDefaultValue(CustomerType.Unknown).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(254);
        builder.Property(x => x.Phone).HasMaxLength(40);
        builder.Property(x => x.SecondaryPhone).HasMaxLength(40);
        builder.Property(x => x.TaxNumber).HasMaxLength(30);
        builder.Property(x => x.Country).HasMaxLength(100);
        builder.Property(x => x.City).HasMaxLength(100);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.Website).HasMaxLength(300);
        builder.Property(x => x.Industry).HasMaxLength(150);
        builder.Property(x => x.Source).HasMaxLength(100);
        builder.Property(x => x.Note).HasMaxLength(2000);
        builder.Property(x => x.IsActive).IsRequired();

        builder.HasIndex(x => new { x.TenantId, x.Name });
        builder.HasIndex(x => new { x.TenantId, x.Type });
        builder.HasIndex(x => new { x.TenantId, x.Email });
        builder.HasIndex(x => new { x.TenantId, x.TaxNumber });
        builder.HasIndex(x => new { x.TenantId, x.IsActive });

        builder.HasAlternateKey(x => new { x.TenantId, x.Id });
    }
}