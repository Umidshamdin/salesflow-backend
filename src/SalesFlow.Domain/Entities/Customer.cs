using SalesFlow.Domain.Common;
using SalesFlow.Domain.Enums;
using SalesFlow.Domain.Exceptions;

namespace SalesFlow.Domain.Entities;

public sealed class Customer : TenantEntity
{
    public string Name { get; private set; } = string.Empty;
    public CustomerType Type { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? SecondaryPhone { get; private set; }
    public string? TaxNumber { get; private set; }
    public string? Country { get; private set; }
    public string? City { get; private set; }
    public string? Address { get; private set; }
    public string? Website { get; private set; }
    public string? Industry { get; private set; }
    public string? Source { get; private set; }
    public string? Note { get; private set; }
    public bool IsActive { get; private set; }

    private Customer() { }

    public Customer(Guid tenantId, string name, string? email = null, string? phone = null, CustomerType type = CustomerType.Unknown, string? secondaryPhone = null, string? taxNumber = null, string? country = null, string? city = null, string? address = null, string? website = null, string? industry = null, string? source = null, string? note = null) : base(tenantId)
    {
        SetDetails(name, email, phone);
        SetProfile(type, secondaryPhone, taxNumber, country, city, address, website, industry, source, note);
        IsActive = true;
    }

    public void UpdateDetails(string name, string? email, string? phone)
    {
        SetDetails(name, email, phone);
        Touch();
    }

    public void UpdateProfile(string name, string? email, string? phone, CustomerType type, string? secondaryPhone, string? taxNumber, string? country, string? city, string? address, string? website, string? industry, string? source, string? note)
    {
        SetDetails(name, email, phone);
        SetProfile(type, secondaryPhone, taxNumber, country, city, address, website, industry, source, note);
        Touch();
    }

    public void Activate()
    {
        if (IsActive) return;
        IsActive = true;
        Touch();
    }

    public void Deactivate()
    {
        if (!IsActive) return;
        IsActive = false;
        Touch();
    }

    private void SetDetails(string name, string? email, string? phone)
    {
        Name = DomainRules.Required(name, nameof(Name), 200);
        Email = DomainRules.Email(email);
        Phone = DomainRules.Optional(phone, nameof(Phone), 40);
    }

    private void SetProfile(CustomerType type, string? secondaryPhone, string? taxNumber, string? country, string? city, string? address, string? website, string? industry, string? source, string? note)
    {
        if (!Enum.IsDefined(type)) throw new DomainException("Invalid customer type.");

        Type = type;
        SecondaryPhone = DomainRules.Optional(secondaryPhone, nameof(SecondaryPhone), 40);
        TaxNumber = DomainRules.Optional(taxNumber, nameof(TaxNumber), 30);
        Country = DomainRules.Optional(country, nameof(Country), 100);
        City = DomainRules.Optional(city, nameof(City), 100);
        Address = DomainRules.Optional(address, nameof(Address), 500);
        Website = DomainRules.Optional(website, nameof(Website), 300);
        Industry = DomainRules.Optional(industry, nameof(Industry), 150);
        Source = DomainRules.Optional(source, nameof(Source), 100);
        Note = DomainRules.Optional(note, nameof(Note), 2000);

        if (Website is not null && (!Uri.TryCreate(Website, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
            throw new DomainException("Invalid website URL.");
    }
}