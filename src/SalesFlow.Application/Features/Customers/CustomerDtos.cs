namespace SalesFlow.Application.Features.Customers;

public sealed record CreateCustomerRequest(
    string Name,
    string? Email = null,
    string? Phone = null,
    string? Type = null,
    string? SecondaryPhone = null,
    string? TaxNumber = null,
    string? Country = null,
    string? City = null,
    string? Address = null,
    string? Website = null,
    string? Industry = null,
    string? Source = null,
    string? Note = null);

public sealed record UpdateCustomerRequest(
    string Name,
    string? Email = null,
    string? Phone = null,
    string? Type = null,
    string? SecondaryPhone = null,
    string? TaxNumber = null,
    string? Country = null,
    string? City = null,
    string? Address = null,
    string? Website = null,
    string? Industry = null,
    string? Source = null,
    string? Note = null);

public sealed record CustomerDto(
    Guid Id,
    Guid TenantId,
    string Name,
    string? Email,
    string? Phone,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    string Type = "Unknown",
    string? SecondaryPhone = null,
    string? TaxNumber = null,
    string? Country = null,
    string? City = null,
    string? Address = null,
    string? Website = null,
    string? Industry = null,
    string? Source = null,
    string? Note = null);

public sealed record CreateContactRequest(Guid CustomerId, string FullName, string? Email = null, string? Phone = null);
public sealed record UpdateContactRequest(string FullName, string? Email, string? Phone);
public sealed record ContactDto(Guid Id, Guid TenantId, Guid CustomerId, string FullName, string? Email, string? Phone, DateTime CreatedAt);