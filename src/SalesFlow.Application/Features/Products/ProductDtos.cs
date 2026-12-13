namespace SalesFlow.Application.Features.Products;

public sealed record CreateProductRequest(
    string? Sku,
    string Name,
    string? Description,
    decimal UnitPrice,
    string Currency = "AZN",
    string? Type = null,
    string? Category = null,
    string? Barcode = null,
    string? Brand = null,
    string? Unit = null,
    string? Supplier = null,
    string? ImageUrl = null,
    decimal? CostPrice = null);

public sealed record UpdateProductRequest(
    string? Sku,
    string Name,
    string? Description,
    decimal UnitPrice,
    string Currency,
    string? Type = null,
    string? Category = null,
    string? Barcode = null,
    string? Brand = null,
    string? Unit = null,
    string? Supplier = null,
    string? ImageUrl = null,
    decimal? CostPrice = null);

public sealed record ProductDto(
    Guid Id,
    Guid TenantId,
    string Sku,
    string Name,
    string? Description,
    decimal UnitPrice,
    string Currency,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    string Type = "Unknown",
    string? Category = null,
    string? Barcode = null,
    string? Brand = null,
    string? Unit = null,
    string? Supplier = null,
    string? ImageUrl = null,
    decimal? CostPrice = null,
    decimal? Profit = null,
    decimal? MarginPercent = null);

public sealed record ProductSummaryDto(
    int TotalProducts,
    int ActiveProducts,
    int ArchivedProducts,
    int PhysicalProducts,
    int Services);