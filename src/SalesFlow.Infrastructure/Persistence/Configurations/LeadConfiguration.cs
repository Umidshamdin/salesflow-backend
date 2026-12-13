using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesFlow.Domain.Entities;

namespace SalesFlow.Infrastructure.Persistence.Configurations;

internal sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        builder.ToTable("Leads");
        EntityConfiguration.ConfigureTenantEntity(builder);
        builder.Property(x => x.Phone).HasMaxLength(40);
        builder.Property(x => x.Source).HasMaxLength(120);
        builder.Property(x => x.Priority).HasMaxLength(10).HasDefaultValue("Normal").IsRequired();
        builder.Property(x => x.Note).HasMaxLength(2000);
        builder.Property(x => x.Status).IsConcurrencyToken();
        builder.HasOne<TenantMember>().WithMany().HasForeignKey(x => new { x.TenantId, x.AssignedMemberId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.FullName).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(254);
        builder.Property(x => x.CompanyName).HasMaxLength(200);
        builder.Property(x => x.Status).HasConversion<int>().IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.Status });
        builder.HasOne<Customer>().WithMany().HasForeignKey(x => new { x.TenantId, x.ConvertedCustomerId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
