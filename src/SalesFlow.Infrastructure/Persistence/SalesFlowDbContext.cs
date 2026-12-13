using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SalesFlow.Application.Abstractions;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Domain.Common;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;
using SalesFlow.Infrastructure.Identity;

namespace SalesFlow.Infrastructure.Persistence;

public sealed class SalesFlowDbContext : IdentityDbContext<SalesFlowUser>, IUnitOfWork
{
    private readonly ICurrentUser _currentUser;

    public Guid? CurrentTenantId => _currentUser.TenantId;

    private Guid? _acceptingInvitation;
    public DbSet<TenantInvitation> TenantInvitations => Set<TenantInvitation>();
    public DbSet<NotificationReceipt> NotificationReceipts => Set<NotificationReceipt>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<TenantMember> TenantMembers => Set<TenantMember>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerContact> CustomerContacts => Set<CustomerContact>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<DealProduct> DealProducts => Set<DealProduct>();
    public DbSet<SalesTask> SalesTasks => Set<SalesTask>();
    public DbSet<SalesActivity> SalesActivities => Set<SalesActivity>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<SalesQuote> SalesQuotes => Set<SalesQuote>();
    public DbSet<SalesQuoteLine> SalesQuoteLines => Set<SalesQuoteLine>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesPayment> SalesPayments => Set<SalesPayment>();
    public DbSet<CrmPipeline> CrmPipelines => Set<CrmPipeline>();
    public DbSet<CrmPipelineStage> CrmPipelineStages => Set<CrmPipelineStage>();
    public DbSet<CrmDealPipelinePosition> CrmDealPipelinePositions => Set<CrmDealPipelinePosition>();
    public DbSet<CrmNote> CrmNotes => Set<CrmNote>();
    public DbSet<CrmTag> CrmTags => Set<CrmTag>();
    public DbSet<CrmRecordTag> CrmRecordTags => Set<CrmRecordTag>();
    public DbSet<CrmCustomFieldDefinition> CrmCustomFieldDefinitions => Set<CrmCustomFieldDefinition>();
    public DbSet<CrmCustomFieldValue> CrmCustomFieldValues => Set<CrmCustomFieldValue>();
    public DbSet<SalesGoal> SalesGoals => Set<SalesGoal>();
    public DbSet<CrmAuditEvent> CrmAuditEvents => Set<CrmAuditEvent>();

    public SalesFlowDbContext(DbContextOptions<SalesFlowDbContext> options, ICurrentUser currentUser) : base(options)
    {
        _currentUser = currentUser;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesFlowDbContext).Assembly);

        ConfigureFilter<TenantInvitation>(modelBuilder);
        ConfigureFilter<NotificationReceipt>(modelBuilder);
        ConfigureFilter<Organization>(modelBuilder);
        ConfigureFilter<TenantMember>(modelBuilder);
        ConfigureFilter<Customer>(modelBuilder);
        ConfigureFilter<CustomerContact>(modelBuilder);
        ConfigureFilter<Lead>(modelBuilder);
        ConfigureFilter<Deal>(modelBuilder);
        ConfigureFilter<DealProduct>(modelBuilder);
        ConfigureFilter<SalesTask>(modelBuilder);
        ConfigureFilter<SalesActivity>(modelBuilder);
        ConfigureFilter<Product>(modelBuilder);
        ConfigureFilter<StockMovement>(modelBuilder);
        ConfigureFilter<SalesQuote>(modelBuilder);
        ConfigureFilter<SalesQuoteLine>(modelBuilder);
        ConfigureFilter<SalesOrder>(modelBuilder);
        ConfigureFilter<SalesInvoice>(modelBuilder);
        ConfigureFilter<SalesPayment>(modelBuilder);
        ConfigureFilter<CrmPipeline>(modelBuilder);
        ConfigureFilter<CrmPipelineStage>(modelBuilder);
        ConfigureFilter<CrmDealPipelinePosition>(modelBuilder);
        ConfigureFilter<CrmNote>(modelBuilder);
        ConfigureFilter<CrmTag>(modelBuilder);
        ConfigureFilter<CrmRecordTag>(modelBuilder);
        ConfigureFilter<CrmCustomFieldDefinition>(modelBuilder);
        ConfigureFilter<CrmCustomFieldValue>(modelBuilder);
        ConfigureFilter<SalesGoal>(modelBuilder);
        ConfigureFilter<CrmAuditEvent>(modelBuilder);

        modelBuilder.Entity<SalesOrder>().Property(x => x.Status).IsConcurrencyToken();

        modelBuilder.Entity<SalesQuote>().Property(x => x.Status).IsConcurrencyToken();
        modelBuilder.Entity<SalesQuote>().Property(x => x.NetAmount).IsConcurrencyToken();
        modelBuilder.Entity<SalesQuote>().Property(x => x.TaxAmount).IsConcurrencyToken();

        modelBuilder.Entity<SalesFlowUser>().Property(x => x.DisplayName).HasMaxLength(160);
    }

    private void ConfigureFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : TenantEntity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(x => CurrentTenantId.HasValue && x.TenantId == CurrentTenantId.Value);
    }

    public override int SaveChanges() => SaveChanges(true);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        VerifyTenantWrites();

        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (DbUpdateConcurrencyException ex) when (IsCommercialConcurrency(ex))
        {
            throw new ConflictException("The record was changed by another operation. Refresh and try again.");
        }
        catch (DbUpdateException ex) when (IsKnownUniqueViolation(ex))
        {
            throw new ConflictException("The record or operation already exists.");
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => SaveChangesAsync(true, cancellationToken);

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        VerifyTenantWrites();

        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex) when (IsCommercialConcurrency(ex))
        {
            throw new ConflictException("The record was changed by another operation. Refresh and try again.");
        }
        catch (DbUpdateException ex) when (IsKnownUniqueViolation(ex))
        {
            throw new ConflictException("The record or operation already exists.");
        }
    }

    private static bool IsCommercialConcurrency(DbUpdateConcurrencyException exception)
        => exception.Entries.Any(x => x.Entity is Product or SalesOrder or SalesQuote or SalesInvoice or Lead or Deal or SalesTask or TenantMember or TenantInvitation);

    private static bool IsKnownUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgres &&
               postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
               postgres.ConstraintName is not null;
    }

    private void VerifyTenantWrites()
    {
        ChangeTracker.DetectChanges();

        var tenantEntries = ChangeTracker.Entries<Tenant>()
            .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();

        var dataEntries = ChangeTracker.Entries<TenantEntity>()
            .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();

        if (tenantEntries.Length == 0 && dataEntries.Length == 0) return;

        if (dataEntries.Any(x => x.Entity is StockMovement && x.State != EntityState.Added))
            throw new ForbiddenException("Stock movement history cannot be modified or deleted.");

        if (_acceptingInvitation is Guid invitationId && tenantEntries.Length == 0 && dataEntries.Length == 2)
        {
            var invitation = dataEntries.SingleOrDefault(x => x.Entity is TenantInvitation && x.State == EntityState.Modified)?.Entity as TenantInvitation;
            var member = dataEntries.SingleOrDefault(x => x.Entity is TenantMember && x.State == EntityState.Added)?.Entity as TenantMember;
            if (invitation?.Id == invitationId && invitation.AcceptedAt.HasValue && member?.TenantId == invitation.TenantId && member.Role == invitation.Role && member.IdentityUserId == _currentUser.UserId) return;
        }
        if (IsValidOnboarding(tenantEntries, dataEntries)) return;

        var selectedTenantId = _currentUser.TenantId;

        if (selectedTenantId is null || selectedTenantId == Guid.Empty)
            throw new ForbiddenException("A selected tenant is required for CRM writes.");

        if (tenantEntries.Any(x => x.State == EntityState.Added || x.Entity.Id != selectedTenantId.Value))
            throw new ForbiddenException("Cannot modify another tenant.");

        foreach (var entry in dataEntries)
        {
            if (entry.Entity.TenantId != selectedTenantId.Value)
                throw new ForbiddenException("Cross-tenant write denied.");

            if (entry.State is EntityState.Modified or EntityState.Deleted &&
                entry.Property(nameof(TenantEntity.TenantId)).OriginalValue is Guid originalTenantId &&
                originalTenantId != selectedTenantId.Value)
                throw new ForbiddenException("Tenant changes are not allowed.");
        }
    }

    public async Task<Guid> AcceptInvitationAsync(string tokenHash, CancellationToken ct)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId)) throw new UnauthorizedAccessException();
        var email = await Users.AsNoTracking().Where(x => x.Id == userId).Select(x => x.Email).SingleOrDefaultAsync(ct);
        var invitation = await TenantInvitations.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.TokenHash == tokenHash, ct);
        if (invitation is null || !string.Equals(invitation.Email, email, StringComparison.OrdinalIgnoreCase)) throw new ForbiddenException("Invitation is invalid or belongs to another account.");
        if (invitation.RevokedAt.HasValue || invitation.AcceptedAt.HasValue || invitation.ExpiresAt <= DateTimeOffset.UtcNow) throw new ConflictException("Invitation expired or already used.");
        var tenant = await Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == invitation.TenantId && x.Status == TenantStatus.Active, ct);
        var issuer = await TenantMembers.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == invitation.TenantId && x.Id == invitation.IssuerMemberId && x.IsActive, ct);
        if (tenant is null || issuer is null || (issuer.Role != MemberRole.Owner && (issuer.Role != MemberRole.Admin || invitation.Role == MemberRole.Admin))) throw new ForbiddenException("Invitation issuer is no longer authorized.");
        if (await TenantMembers.IgnoreQueryFilters().AnyAsync(x => x.TenantId == invitation.TenantId && x.IdentityUserId == userId, ct)) throw new ConflictException("You already have a membership in this workspace.");
        invitation.Accept();
        TenantMembers.Add(new TenantMember(invitation.TenantId, userId, invitation.Role));
        _acceptingInvitation = invitation.Id;
        try { await SaveChangesAsync(ct); }
        finally { _acceptingInvitation = null; }
        return invitation.TenantId;
    }

    private bool IsValidOnboarding(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<Tenant>[] tenants,
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TenantEntity>[] entries)
    {
        if (string.IsNullOrWhiteSpace(_currentUser.UserId) || tenants.Length != 1 || tenants[0].State != EntityState.Added || entries.Length != 2)
            return false;

        var tenant = tenants[0].Entity;

        var organization = entries.SingleOrDefault(x => x.Entity is Organization && x.State == EntityState.Added)?.Entity as Organization;
        var owner = entries.SingleOrDefault(x => x.Entity is TenantMember && x.State == EntityState.Added)?.Entity as TenantMember;

        return organization?.TenantId == tenant.Id &&
               owner?.TenantId == tenant.Id &&
               owner.Role == MemberRole.Owner &&
               owner.IdentityUserId == _currentUser.UserId;
    }
}