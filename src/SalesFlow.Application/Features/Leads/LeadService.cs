using System.Linq.Expressions;
using SalesFlow.Application.Abstractions;
using SalesFlow.Application.Common.Data;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Application.Common.Pagination;
using SalesFlow.Application.Common.Validation;
using SalesFlow.Application.Mapping;
using SalesFlow.Application.Security;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;

namespace SalesFlow.Application.Features.Leads;

public sealed class LeadService
{
    private readonly AccessGuard _guard;
    private readonly ITenantRepository<Lead> _leads;
    private readonly ITenantRepository<Customer> _customers;
    private readonly ITenantMemberRepository _members;
    private readonly IUnitOfWork _unitOfWork;

    public LeadService(AccessGuard guard, ITenantRepository<Lead> leads, ITenantRepository<Customer> customers, IUnitOfWork unitOfWork, ITenantMemberRepository members)
    {
        _guard = guard;
        _leads = leads;
        _customers = customers;
        _unitOfWork = unitOfWork;
        _members = members;
    }

    public async Task<PagedResult<LeadDto>> ListAsync(PageRequest page, LeadStatus? status = null, CancellationToken cancellationToken = default)
    {
        if (status.HasValue) RequestRules.ValidEnum(status.Value, nameof(status));
        var access = await _guard.RequireAsync(cancellationToken);
        Expression<Func<Lead, bool>> filter = x => !status.HasValue || x.Status == status.Value;
        var result = await _leads.PageOwnedAsync(access.TenantId, page, filter, cancellationToken);
        return result.Map(x => x.ToDto());
    }

    public async Task<LeadDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken);
        return (await _leads.GetRequiredAsync(access.TenantId, id, cancellationToken)).ToDto();
    }

    public async Task<LeadDto> CreateAsync(CreateLeadRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ValidationException("Request is required.");
        var access = await _guard.RequireAsync(cancellationToken);
        var lead = new Lead(access.TenantId, request.FullName, request.Email, request.CompanyName);
        await ApplyProfile(lead, request, access, cancellationToken);
        await _leads.AddAsync(lead, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return lead.ToDto();
    }

    public async Task<LeadDto> UpdateAsync(Guid id, CreateLeadRequest request, CancellationToken ct)
    {
        var access = await _guard.RequireAsync(ct);
        var lead = await _leads.GetRequiredAsync(access.TenantId, id, ct);
        await ApplyProfile(lead, request, access, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return lead.ToDto();
    }

    private async Task ApplyProfile(Lead lead, CreateLeadRequest request, AccessContext access, CancellationToken ct)
    {
        if (request.AssignedMemberId is Guid memberId)
        {
            var member = await _members.GetRequiredAsync(access.TenantId, memberId, ct);
            if (!member.IsActive && lead.AssignedMemberId != memberId) throw new ConflictException("Inactive member.");
        }
        if (access.Role == MemberRole.Sales && request.AssignedMemberId != lead.AssignedMemberId && request.AssignedMemberId != access.MemberId) throw new ForbiddenException("Cannot assign another employee.");
        lead.UpdateProfile(request.FullName, request.Email, request.CompanyName, request.Phone, request.Source, request.Priority, request.AssignedMemberId, request.Note);
    }

    public Task<LeadDto> MarkContactedAsync(Guid id, CancellationToken cancellationToken = default) => ChangeAsync(id, x => x.MarkContacted(), cancellationToken);
    public Task<LeadDto> QualifyAsync(Guid id, CancellationToken cancellationToken = default) => ChangeAsync(id, x => x.Qualify(), cancellationToken);
    public Task<LeadDto> MarkLostAsync(Guid id, CancellationToken cancellationToken = default) => ChangeAsync(id, x => x.MarkLost(), cancellationToken);

    public async Task<ConvertLeadResult> ConvertAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken);
        var lead = await _leads.GetRequiredAsync(access.TenantId, id, cancellationToken);
        if (lead.Status != LeadStatus.Qualified) throw new ConflictException("Lead must be qualified before conversion.");

        var customerName = string.IsNullOrWhiteSpace(lead.CompanyName) ? lead.FullName : lead.CompanyName;
        var customer = new Customer(access.TenantId, customerName, lead.Email, lead.Phone, string.IsNullOrWhiteSpace(lead.CompanyName) ? CustomerType.Individual : CustomerType.Company, source: lead.Source, note: lead.Note);
        lead.ConvertToCustomer(customer.Id);
        await _customers.AddAsync(customer, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return new ConvertLeadResult(lead.ToDto(), customer.Id);
    }

    private async Task<LeadDto> ChangeAsync(Guid id, Action<Lead> change, CancellationToken cancellationToken)
    {
        var access = await _guard.RequireAsync(cancellationToken);
        var lead = await _leads.GetRequiredAsync(access.TenantId, id, cancellationToken);
        change(lead);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return lead.ToDto();
    }
}
