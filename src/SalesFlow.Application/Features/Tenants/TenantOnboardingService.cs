using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SalesFlow.Application.Abstractions;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Application.Common.Validation;
using SalesFlow.Application.Mapping;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;

namespace SalesFlow.Application.Features.Tenants;

public sealed class TenantOnboardingService
{
    private const int MaxSlugLength = 48;

    private readonly ICurrentUser _user;
    private readonly ITenantCatalog _tenants;
    private readonly ITenantRepository<Organization> _organizations;
    private readonly ITenantMemberRepository _members;
    private readonly IUnitOfWork _unitOfWork;

    public TenantOnboardingService(ICurrentUser user, ITenantCatalog tenants, ITenantRepository<Organization> organizations, ITenantMemberRepository members, IUnitOfWork unitOfWork)
    {
        _user = user;
        _tenants = tenants;
        _organizations = organizations;
        _members = members;
        _unitOfWork = unitOfWork;
    }

    public async Task<TenantCreatedDto> CreateAsync(CreateTenantRequest request, CancellationToken cancellationToken = default)
    {
        var userId = _user.UserId;

        if (string.IsNullOrWhiteSpace(userId)) throw new UnauthorizedAccessException("Login is required to create a workspace.");
        if (request is null) throw new ValidationException("Request is required.");
        if (string.IsNullOrWhiteSpace(request.Name)) throw new ValidationException("Company name is required.");

        var name = request.Name.Trim();
        var slug = await GenerateUniqueSlugAsync(name, cancellationToken);

        var tenant = new Tenant(name, slug);
        var organization = new Organization(tenant.Id, request.LegalName, request.CountryCode, request.WebsiteUrl);
        var owner = new TenantMember(tenant.Id, userId, MemberRole.Owner);

        await _tenants.AddAsync(tenant, cancellationToken);
        await _organizations.AddAsync(organization, cancellationToken);
        await _members.AddAsync(owner, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new TenantCreatedDto(tenant.ToDto(), organization.Id, owner.Id);
    }

    private async Task<string> GenerateUniqueSlugAsync(string name, CancellationToken cancellationToken)
    {
        var baseSlug = GenerateSlug(name);
        var slug = baseSlug;
        var counter = 2;

        while (await _tenants.GetBySlugAsync(slug, cancellationToken) is not null)
        {
            var suffix = $"-{counter}";
            slug = $"{TrimSlug(baseSlug, MaxSlugLength - suffix.Length)}{suffix}";
            counter++;
        }

        return slug;
    }

    private static string GenerateSlug(string name)
    {
        var value = name.Trim().Replace('İ', 'i').ToLowerInvariant().Replace('ə', 'e').Replace('ı', 'i').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();

        foreach (var character in value)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                builder.Append(character);
        }

        var slug = Regex.Replace(builder.ToString(), @"[^a-z0-9]+", "-").Trim('-');

        if (slug.Length < 3) slug = string.IsNullOrEmpty(slug) ? "workspace" : $"ws-{slug}";

        return TrimSlug(slug, MaxSlugLength);
    }

    private static string TrimSlug(string slug, int maxLength)
    {
        return slug.Length > maxLength ? slug[..maxLength].TrimEnd('-') : slug;
    }
}