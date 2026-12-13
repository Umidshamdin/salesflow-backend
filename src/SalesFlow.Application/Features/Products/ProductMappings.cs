using SalesFlow.Domain.Entities;

namespace SalesFlow.Application.Features.Products;

public static class ProductMappings
{
    public static ProductDto ToDto(this Product product)
    {
        decimal? profit = product.CostPrice.HasValue ? product.UnitPrice - product.CostPrice.Value : null;
        decimal? margin = profit.HasValue && product.UnitPrice > 0 ? decimal.Round(profit.Value / product.UnitPrice * 100m, 2) : null;

        return new ProductDto(product.Id, product.TenantId, product.Sku, product.Name, product.Description, product.UnitPrice, product.Currency, product.IsActive, product.CreatedAt, product.UpdatedAt, product.Type.ToString(), product.Category, product.Barcode, product.Brand, product.Unit, product.Supplier, product.ImageUrl, product.CostPrice, profit, margin);
    }
}