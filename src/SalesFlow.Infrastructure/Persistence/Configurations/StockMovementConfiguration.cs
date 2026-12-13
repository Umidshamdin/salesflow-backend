using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesFlow.Domain.Entities;

namespace SalesFlow.Infrastructure.Persistence.Configurations;

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.ToTable("StockMovements");
        EntityConfiguration.ConfigureTenantEntity(builder);

        builder.Property(x => x.ProductId).IsRequired();
        builder.Property(x => x.ActorMemberId).IsRequired();
        builder.Property(x => x.Type).HasConversion<int>().IsRequired();
        builder.Property(x => x.RequestedQuantity).HasPrecision(18, 3).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(18, 3).IsRequired();
        builder.Property(x => x.PreviousStock).HasPrecision(18, 3).IsRequired();
        builder.Property(x => x.CurrentStock).HasPrecision(18, 3).IsRequired();
        builder.Property(x => x.Note).HasMaxLength(1000);

        builder.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.TenantId, x.ProductId, x.CreatedAt });
        builder.HasIndex(x => new { x.TenantId, x.Type });
        builder.HasIndex(x => new { x.TenantId, x.ActorMemberId });
        builder.HasIndex(x => new { x.TenantId, x.OrderId, x.ProductId }).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.ProductId, x.OperationId }).IsUnique();
    }
}