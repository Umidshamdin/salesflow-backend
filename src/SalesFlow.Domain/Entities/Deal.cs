using SalesFlow.Domain.Common;
using SalesFlow.Domain.Enums;
using SalesFlow.Domain.Exceptions;

namespace SalesFlow.Domain.Entities;

public sealed class Deal : TenantEntity
{
    public Guid CustomerId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = string.Empty;
    public DealStage Stage { get; private set; }
    public DateTime? ClosedAt { get; private set; }

    public Guid? AssignedMemberId { get; private set; }
    public DateOnly? ExpectedCloseDate { get; private set; }
    public int? ProbabilityPercent { get; private set; }
    public string? Note { get; private set; }
    public string? LostReason { get; private set; }

    public void UpdateProfile(string title, decimal amount, Guid? assignedMemberId, DateOnly? expectedCloseDate, int? probabilityPercent, string? note)
    {
        EnsureOpen();
        if (probabilityPercent is < 0 or > 100) throw new DomainException("Invalid probability.");
        Title = DomainRules.Required(title, nameof(Title), 200);
        if (amount != Amount) SetAmount(amount);
        AssignedMemberId = assignedMemberId;
        ExpectedCloseDate = expectedCloseDate;
        ProbabilityPercent = probabilityPercent;
        Note = DomainRules.Optional(note, nameof(Note), 2000);
        MarkChanged();
    }

    public void MarkLostWithReason(string reason)
    {
        EnsureOpen();
        LostReason = DomainRules.Required(reason, nameof(LostReason), 500);
        MarkLost();
    }

    public Guid Version { get; private set; } = Guid.NewGuid();

    public void RecalculateProducts(decimal amount)
    {
        EnsureOpen();
        if (amount < 0 || amount > 999_999_999_999m || amount != decimal.Round(amount, 2)) throw new DomainException("Invalid line total.");
        Amount = amount;
        MarkChanged();
    }

    private void MarkChanged() { Version = Guid.NewGuid(); Touch(); }

    private Deal() { }

    public Deal(Guid tenantId, Guid customerId, string title, decimal amount, string currency = "USD") : base(tenantId)
    {
        DomainRules.RequiredId(customerId, nameof(CustomerId));
        CustomerId = customerId;
        Title = DomainRules.Required(title, nameof(Title), 200);
        SetAmount(amount);
        Currency = DomainRules.Currency(currency);
        Stage = DealStage.Prospecting;
    }
    public void UpdateTitle(string title)
    {
        EnsureOpen();
        Title = DomainRules.Required(title, nameof(Title), 200);
        MarkChanged();
    }
    public void ChangeAmount(decimal amount)
    {
        EnsureOpen();
        SetAmount(amount);
        MarkChanged();
    }
    public void MoveTo(DealStage stage)
    {
        EnsureOpen();
        if (stage is not (DealStage.Prospecting or DealStage.Qualification or
            DealStage.Proposal or DealStage.Negotiation))
            throw new DomainException("Use MarkWon or MarkLost to close a deal.");
        Stage = stage;
        MarkChanged();
    }
    public void MarkWon() => Close(DealStage.Won);
    public void MarkLost() => Close(DealStage.Lost);
    private void Close(DealStage stage)
    {
        EnsureOpen();
        Stage = stage;
        ClosedAt = DateTime.Now;
        MarkChanged();
    }
    private void EnsureOpen()
    {
        if (Stage is DealStage.Won or DealStage.Lost) throw new DomainException("A closed deal cannot be changed.");
    }
    private void SetAmount(decimal amount)
    {
        if (amount <= 0 || amount > 999_999_999_999m || amount != decimal.Round(amount, 2)) throw new DomainException("Deal amount must be greater than zero.");
        Amount = amount;
    }
}