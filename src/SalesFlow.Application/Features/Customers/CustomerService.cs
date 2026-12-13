using System.Linq.Expressions;
using SalesFlow.Application.Abstractions;
using SalesFlow.Application.Common.Data;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Application.Common.Pagination;
using SalesFlow.Application.Mapping;
using SalesFlow.Application.Security;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;

namespace SalesFlow.Application.Features.Customers;

public sealed class CustomerService
{
    private readonly AccessGuard _guard;
    private readonly ITenantRepository<Customer> _customers;
    private readonly IUnitOfWork _unitOfWork;

    public CustomerService(AccessGuard guard, ITenantRepository<Customer> customers, IUnitOfWork unitOfWork)
    {
        _guard = guard;
        _customers = customers;
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<CustomerDto>> ListAsync(PageRequest page, string? search = null, bool? active = null, CancellationToken cancellationToken = default, string? type = null)
    {
        var access = await _guard.RequireAsync(cancellationToken);
        var term = search?.Trim().ToLowerInvariant();
        CustomerType? customerType = string.IsNullOrWhiteSpace(type) ? null : ParseType(type, true);

        Expression<Func<Customer, bool>> filter = x =>
            (string.IsNullOrEmpty(term) ||
             x.Name.ToLower().Contains(term) ||
             (x.Email != null && x.Email.ToLower().Contains(term)) ||
             (x.Phone != null && x.Phone.ToLower().Contains(term)) ||
             (x.SecondaryPhone != null && x.SecondaryPhone.ToLower().Contains(term)) ||
             (x.TaxNumber != null && x.TaxNumber.ToLower().Contains(term)) ||
             (x.City != null && x.City.ToLower().Contains(term)) ||
             (x.Country != null && x.Country.ToLower().Contains(term)) ||
             (x.Industry != null && x.Industry.ToLower().Contains(term))) &&
            (!active.HasValue || x.IsActive == active.Value) &&
            (!customerType.HasValue || x.Type == customerType.Value);

        var result = await _customers.PageOwnedAsync(access.TenantId, page, filter, cancellationToken);
        return result.Map(x => MapCustomer(x));
    }

    public async Task<CustomerDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken);
        var customer = await _customers.GetRequiredAsync(access.TenantId, id, cancellationToken);
        return MapCustomer(customer);
    }

    public async Task<CustomerDto> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ValidationException("Request is required.");

        var access = await _guard.RequireAsync(cancellationToken);
        var type = ParseType(request.Type);

        var customer = new Customer(access.TenantId, request.Name, request.Email, request.Phone, type, request.SecondaryPhone, request.TaxNumber, request.Country, request.City, request.Address, request.Website, request.Industry, request.Source, request.Note);

        await _customers.AddAsync(customer, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapCustomer(customer);
    }

    public async Task<CustomerDto> UpdateAsync(Guid id, UpdateCustomerRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ValidationException("Request is required.");

        var access = await _guard.RequireAsync(cancellationToken);
        var customer = await _customers.GetRequiredAsync(access.TenantId, id, cancellationToken);

        if (!customer.IsActive) throw new ConflictException("Inactive customer cannot be updated.");

        var type = ParseType(request.Type);

        customer.UpdateProfile(request.Name, request.Email, request.Phone, type, request.SecondaryPhone, request.TaxNumber, request.Country, request.City, request.Address, request.Website, request.Industry, request.Source, request.Note);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapCustomer(customer);
    }

    public async Task<CustomerDto> ActivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken, MemberRole.Owner, MemberRole.Admin, MemberRole.Manager);
        var customer = await _customers.GetRequiredAsync(access.TenantId, id, cancellationToken);

        customer.Activate();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapCustomer(customer);
    }

    public async Task<CustomerDto> DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken, MemberRole.Owner, MemberRole.Admin, MemberRole.Manager);
        var customer = await _customers.GetRequiredAsync(access.TenantId, id, cancellationToken);

        customer.Deactivate();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapCustomer(customer);
    }

    private static CustomerType ParseType(string? value, bool allowUnknown = false)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            "individual" => CustomerType.Individual,
            "company" => CustomerType.Company,
            "unknown" when allowUnknown => CustomerType.Unknown,
            _ => throw new ValidationException("A valid customer type is required.")
        };
    }

    private static CustomerDto MapCustomer(Customer customer)
    {
        return new CustomerDto(customer.Id, customer.TenantId, customer.Name, customer.Email, customer.Phone, customer.IsActive, customer.CreatedAt, customer.UpdatedAt, customer.Type.ToString(), customer.SecondaryPhone, customer.TaxNumber, customer.Country, customer.City, customer.Address, customer.Website, customer.Industry, customer.Source, customer.Note);
    }
}