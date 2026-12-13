using SalesFlow.Domain.Enums;

namespace SalesFlow.Application.Features.Deals;
public sealed record CreateDealRequest(Guid CustomerId, string Title, decimal Amount, string Currency = "USD", Guid? AssignedMemberId = null, DateOnly? ExpectedCloseDate = null, int? ProbabilityPercent = null, string? Note = null);
public sealed record UpdateDealRequest(string Title, decimal Amount, Guid? AssignedMemberId, DateOnly? ExpectedCloseDate, int? ProbabilityPercent, string? Note);
public sealed record LoseDealRequest(string Reason);
public sealed record UpdateDealTitleRequest(string Title);
public sealed record ChangeDealAmountRequest(decimal Amount);
public sealed record DealDto(Guid Id, Guid TenantId, Guid CustomerId, string Title, decimal Amount, string Currency, DealStage Stage, DateTime? ClosedAt, DateTime CreatedAt, DateTime? UpdatedAt, Guid? AssignedMemberId = null, DateOnly? ExpectedCloseDate = null, int? ProbabilityPercent = null, string? Note = null, string? LostReason = null);
