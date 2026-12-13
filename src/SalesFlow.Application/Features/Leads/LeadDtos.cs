using SalesFlow.Domain.Enums;

namespace SalesFlow.Application.Features.Leads;
public sealed record CreateLeadRequest(string FullName, string? Email = null, string? CompanyName = null, string? Phone = null, string? Source = null, string Priority = "Normal", Guid? AssignedMemberId = null, string? Note = null);
public sealed record LeadDto(Guid Id, Guid TenantId, string FullName, string? Email, string? CompanyName, LeadStatus Status, Guid? ConvertedCustomerId, DateTime CreatedAt, DateTime? UpdatedAt, string? Phone = null, string? Source = null, string Priority = "Normal", Guid? AssignedMemberId = null, string? Note = null);
public sealed record ConvertLeadResult(LeadDto Lead, Guid CustomerId);
