using SalesFlow.Domain.Common;

namespace SalesFlow.Domain.Entities;

public sealed class NotificationReceipt : TenantEntity
{
    public Guid MemberId { get; private set; }
    public string AlertKey { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public int Count { get; private set; }
    public DateTimeOffset ReadAt { get; private set; }
    private NotificationReceipt() { }
    public NotificationReceipt(Guid tenantId, Guid memberId, string alertKey, string title, int count) : base(tenantId)
    {
        DomainRules.RequiredId(memberId, nameof(MemberId));
        MemberId = memberId;
        AlertKey = DomainRules.Required(alertKey, nameof(AlertKey), 40);
        Title = DomainRules.Required(title, nameof(Title), 160);
        Count = count;
        ReadAt = DateTimeOffset.UtcNow;
    }
}
