using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesFlow.Domain.Entities;

namespace SalesFlow.Infrastructure.Persistence.Configurations;

internal sealed class TenantInvitationConfiguration : IEntityTypeConfiguration<TenantInvitation>
{
    public void Configure(EntityTypeBuilder<TenantInvitation> b)
    {
        b.ToTable("TenantInvitations");
        EntityConfiguration.ConfigureTenantEntity(b);
        b.Property(x => x.Email).HasMaxLength(254).IsRequired();
        b.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.Role).HasConversion<int>();
        b.Property(x => x.AcceptedAt).IsConcurrencyToken();
        b.Property(x => x.RevokedAt).IsConcurrencyToken();
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Email });
        b.HasOne<TenantMember>().WithMany().HasForeignKey(x => new { x.TenantId, x.IssuerMemberId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
internal sealed class NotificationReceiptConfiguration : IEntityTypeConfiguration<NotificationReceipt>
{
    public void Configure(EntityTypeBuilder<NotificationReceipt> b)
    {
        b.ToTable("NotificationReceipts");
        EntityConfiguration.ConfigureTenantEntity(b);
        b.Property(x => x.AlertKey).HasMaxLength(40).IsRequired();
        b.Property(x => x.Title).HasMaxLength(160).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.MemberId, x.ReadAt });
        b.HasOne<TenantMember>().WithMany().HasForeignKey(x => new { x.TenantId, x.MemberId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
