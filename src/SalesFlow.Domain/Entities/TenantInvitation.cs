using SalesFlow.Domain.Common;
using SalesFlow.Domain.Enums;
using SalesFlow.Domain.Exceptions;

namespace SalesFlow.Domain.Entities;

public sealed class TenantInvitation : TenantEntity
{
    public string Email { get; private set; } = string.Empty;
    public string TokenHash { get; private set; } = string.Empty;
    public MemberRole Role { get; private set; }
    public Guid IssuerMemberId { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    private TenantInvitation() { }
    public TenantInvitation(Guid tenantId, string email, string tokenHash, MemberRole role, Guid issuerMemberId) : base(tenantId)
    {
        Email = DomainRules.Email(email) ?? throw new DomainException("Email is required.");
        TokenHash = DomainRules.Required(tokenHash, nameof(TokenHash), 64);
        if (role is not (MemberRole.Admin or MemberRole.Manager or MemberRole.Sales)) throw new DomainException("Invalid invitation role.");
        DomainRules.RequiredId(issuerMemberId, nameof(IssuerMemberId));
        Role = role;
        IssuerMemberId = issuerMemberId;
        ExpiresAt = DateTimeOffset.UtcNow.AddDays(7);
    }
    public void Accept()
    {
        if (AcceptedAt.HasValue || RevokedAt.HasValue || ExpiresAt <= DateTimeOffset.UtcNow) throw new DomainException("Invitation is no longer valid.");
        AcceptedAt = DateTimeOffset.UtcNow;
        Touch();
    }
    public void Revoke()
    {
        if (AcceptedAt.HasValue) throw new DomainException("Accepted invitation cannot be revoked.");
        RevokedAt ??= DateTimeOffset.UtcNow;
        Touch();
    }
}
