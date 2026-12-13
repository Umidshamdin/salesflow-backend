using System.Linq.Expressions;
using SalesFlow.Application.Abstractions;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Application.Common.Pagination;
using SalesFlow.Application.Security;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;

namespace SalesFlow.Application.Features.Products;

public sealed class ProductService : IProductService
{
    private readonly AccessGuard _guard;
    private readonly ITenantRepository<Product> _products;
    private readonly IUnitOfWork _unitOfWork;

    public ProductService(AccessGuard guard, ITenantRepository<Product> products, IUnitOfWork unitOfWork)
    {
        _guard = guard;
        _products = products;
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<ProductDto>> ListAsync(PageRequest page, string? search = null, bool? active = null, CancellationToken cancellationToken = default, string? type = null, string? category = null)
    {
        var access = await _guard.RequireAsync(cancellationToken);
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLowerInvariant();
        var categoryTerm = string.IsNullOrWhiteSpace(category) ? null : category.Trim().ToLowerInvariant();
        ProductType? productType = string.IsNullOrWhiteSpace(type) ? null : ParseType(type, true);

        Expression<Func<Product, bool>> filter = x =>
            (!active.HasValue || x.IsActive == active.Value) &&
            (!productType.HasValue || x.Type == productType.Value) &&
            (categoryTerm == null || (x.Category != null && x.Category.ToLower() == categoryTerm)) &&
            (term == null ||
             x.Name.ToLower().Contains(term) ||
             x.Sku.ToLower().Contains(term) ||
             (x.Barcode != null && x.Barcode.ToLower().Contains(term)) ||
             (x.Category != null && x.Category.ToLower().Contains(term)) ||
             (x.Brand != null && x.Brand.ToLower().Contains(term)) ||
             (x.Supplier != null && x.Supplier.ToLower().Contains(term)));

        var result = await _products.PageAsync(access.TenantId, page, filter, cancellationToken);

        return result.Map(x => MapProduct(x));
    }

    public async Task<ProductSummaryDto> SummaryAsync(CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken);
        var page = new PageRequest(1, 1);

        var total = await _products.PageAsync(access.TenantId, page, cancellationToken: cancellationToken);
        var active = await _products.PageAsync(access.TenantId, page, x => x.IsActive, cancellationToken);
        var physical = await _products.PageAsync(access.TenantId, page, x => x.Type == ProductType.Physical, cancellationToken);
        var services = await _products.PageAsync(access.TenantId, page, x => x.Type == ProductType.Service, cancellationToken);

        return new ProductSummaryDto(total.TotalCount, active.TotalCount, total.TotalCount - active.TotalCount, physical.TotalCount, services.TotalCount);
    }

    public async Task<ProductDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken);
        var product = await GetRequiredAsync(access.TenantId, id, cancellationToken);
        return MapProduct(product);
    }

    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ValidationException("Product request is required.");

        var access = await _guard.RequireAsync(cancellationToken);

        var type = request.Type is null ? ProductType.Unknown : ParseType(request.Type);
        var sku = string.IsNullOrWhiteSpace(request.Sku) ? await GenerateSkuAsync(access.TenantId, type, cancellationToken) : request.Sku.Trim().ToUpperInvariant();

        var product = new Product(access.TenantId, sku, request.Name, request.Description, request.UnitPrice, request.Currency, type, request.Category, request.Barcode, request.Brand, request.Unit, request.Supplier, request.ImageUrl, request.CostPrice);

        await EnsureUniqueSkuAsync(access.TenantId, product.Sku, null, cancellationToken);
        await _products.AddAsync(product, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapProduct(product);
    }

    public async Task<ProductDto> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) throw new ValidationException("Product request is required.");

        var access = await _guard.RequireAsync(cancellationToken);
        var product = await GetRequiredAsync(access.TenantId, id, cancellationToken);

        if (!product.IsActive) throw new ConflictException("Archived product cannot be edited.");

        var sku = string.IsNullOrWhiteSpace(request.Sku) ? product.Sku : request.Sku.Trim().ToUpperInvariant();

        await EnsureUniqueSkuAsync(access.TenantId, sku, id, cancellationToken);

        if (request.Type is null)
        {
            product.Update(sku, request.Name, request.Description, request.UnitPrice, request.Currency);
        }
        else
        {
            var type = ParseType(request.Type);

            product.UpdateProfile(sku, request.Name, request.Description, request.UnitPrice, request.Currency, type, request.Category, request.Barcode, request.Brand, request.Unit, request.Supplier, request.ImageUrl, request.CostPrice);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapProduct(product);
    }

    public async Task<ProductDto> ArchiveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken, MemberRole.Owner, MemberRole.Admin, MemberRole.Manager);
        var product = await GetRequiredAsync(access.TenantId, id, cancellationToken);

        if (!product.IsActive) throw new ConflictException("Product is already archived.");

        product.Archive();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapProduct(product);
    }

    public async Task<ProductDto> ActivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var access = await _guard.RequireAsync(cancellationToken, MemberRole.Owner, MemberRole.Admin, MemberRole.Manager);
        var product = await GetRequiredAsync(access.TenantId, id, cancellationToken);

        product.Activate();

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return MapProduct(product);
    }

    private async Task<Product> GetRequiredAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        return await _products.GetAsync(tenantId, id, ct) ?? throw new NotFoundException("Product not found.");
    }

    private async Task EnsureUniqueSkuAsync(Guid tenantId, string sku, Guid? excludedId, CancellationToken ct)
    {
        if (await _products.AnyAsync(tenantId, x => x.Sku == sku && (!excludedId.HasValue || x.Id != excludedId.Value), ct))
            throw new ConflictException("A product with this SKU already exists in this tenant.");
    }

    private async Task<string> GenerateSkuAsync(Guid tenantId, ProductType type, CancellationToken ct)
    {
        var prefix = type == ProductType.Service ? "SRV" : "PRD";

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var sku = $"{prefix}-{Guid.NewGuid().ToString("N")[..16].ToUpperInvariant()}";

            if (!await _products.AnyAsync(tenantId, x => x.Sku == sku, ct)) return sku;
        }

        throw new ConflictException("Unable to generate a unique product SKU.");
    }

    private static ProductType ParseType(string value, bool allowUnknown = false)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "physical" => ProductType.Physical,
            "service" => ProductType.Service,
            "unknown" when allowUnknown => ProductType.Unknown,
            _ => throw new ValidationException("A valid product type is required.")
        };
    }

    private static ProductDto MapProduct(Product product)
    {
        decimal? profit = product.CostPrice.HasValue ? product.UnitPrice - product.CostPrice.Value : null;
        decimal? margin = profit.HasValue && product.UnitPrice > 0 ? decimal.Round(profit.Value / product.UnitPrice * 100m, 2) : null;

        return new ProductDto(product.Id, product.TenantId, product.Sku, product.Name, product.Description, product.UnitPrice, product.Currency, product.IsActive, product.CreatedAt, product.UpdatedAt, product.Type.ToString(), product.Category, product.Barcode, product.Brand, product.Unit, product.Supplier, product.ImageUrl, product.CostPrice, profit, margin);
    }
}