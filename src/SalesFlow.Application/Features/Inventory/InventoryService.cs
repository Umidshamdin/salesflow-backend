using System.Globalization;
using System.Linq.Expressions;
using SalesFlow.Application.Abstractions;
using SalesFlow.Application.Common.Errors;
using SalesFlow.Application.Common.Pagination;
using SalesFlow.Application.Security;
using SalesFlow.Domain.Entities;
using SalesFlow.Domain.Enums;

namespace SalesFlow.Application.Features.Inventory;

public sealed class InventoryService
{
    private readonly AccessGuard _guard;
    private readonly ITenantRepository<Product> _products;
    private readonly ITenantRepository<StockMovement> _movements;
    private readonly IUnitOfWork _unitOfWork;

    public InventoryService(AccessGuard guard, ITenantRepository<Product> products, ITenantRepository<StockMovement> movements, IUnitOfWork unitOfWork)
    {
        _guard = guard;
        _products = products;
        _movements = movements;
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<InventoryProductDto>> ListAsync(PageRequest page, string? search, string? status, bool? active, CancellationToken ct)
    {
        var access = await _guard.RequireAsync(ct);
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLowerInvariant();
        var stockStatus = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToLowerInvariant();

        if (stockStatus is not (null or "untracked" or "instock" or "lowstock" or "outofstock"))
            throw new ValidationException("Invalid inventory status.");

        Expression<Func<Product, bool>> filter = x =>
            x.Type == ProductType.Physical &&
            (!active.HasValue || x.IsActive == active.Value) &&
            (term == null || x.Name.ToLower().Contains(term) || x.Sku.ToLower().Contains(term) || (x.Barcode != null && x.Barcode.ToLower().Contains(term)) || (x.Category != null && x.Category.ToLower().Contains(term))) &&
            (stockStatus == null ||
             (stockStatus == "untracked" && !x.TrackInventory) ||
             (stockStatus == "instock" && x.TrackInventory && x.StockQuantity > x.MinimumStock) ||
             (stockStatus == "lowstock" && x.TrackInventory && x.StockQuantity > 0 && x.StockQuantity <= x.MinimumStock) ||
             (stockStatus == "outofstock" && x.TrackInventory && x.StockQuantity == 0));

        var result = await _products.PageAsync(access.TenantId, page, filter, ct);

        return result.Map(x => MapProduct(x));
    }

    public async Task<InventoryProductDto> GetAsync(Guid productId, CancellationToken ct)
    {
        var access = await _guard.RequireAsync(ct);
        var product = await GetProductAsync(access.TenantId, productId, ct);

        return MapProduct(product);
    }

    public async Task<InventorySummaryDto> SummaryAsync(CancellationToken ct)
    {
        var access = await _guard.RequireAsync(ct);

        var products = new List<Product>();
        var pageNumber = 1;

        while (true)
        {
            var result = await _products.PageAsync(access.TenantId, new PageRequest(pageNumber, 100), x => x.Type == ProductType.Physical, ct);
            products.AddRange(result.Items);

            if (!result.Items.Any() || products.Count >= result.TotalCount) break;

            pageNumber++;
        }

        var tracked = products.Where(x => x.TrackInventory).ToArray();

        var byCurrency = tracked.GroupBy(x => x.Currency).OrderBy(x => x.Key).Select(g => new InventoryCurrencyDto(
            g.Key,
            decimal.Round(g.Where(x => x.CostPrice.HasValue).Sum(x => x.StockQuantity * x.CostPrice!.Value), 2),
            decimal.Round(g.Sum(x => x.StockQuantity * x.UnitPrice), 2),
            g.Count(x => !x.CostPrice.HasValue && x.StockQuantity > 0)
        )).ToArray();

        return new InventorySummaryDto(
            products.Count,
            tracked.Length,
            products.Count - tracked.Length,
            tracked.Count(x => x.IsActive && x.StockQuantity > 0 && x.StockQuantity <= x.MinimumStock),
            tracked.Count(x => x.IsActive && x.StockQuantity == 0),
            byCurrency
        );
    }

    public async Task<InventoryProductDto> EnableAsync(Guid productId, EnableInventoryRequest request, CancellationToken ct)
    {
        if (request is null || request.OperationId == Guid.Empty)
            throw new ValidationException("A valid inventory request is required.");

        var access = await _guard.RequireAsync(ct, MemberRole.Owner, MemberRole.Admin, MemberRole.Manager);
        var product = await GetProductAsync(access.TenantId, productId, ct);

        Product.ValidateStockQuantity(request.InitialStock);
        Product.ValidateStockQuantity(request.MinimumStock);

        var note = $"Initial balance; minimum stock: {request.MinimumStock.ToString("0.###", CultureInfo.InvariantCulture)}";

        if (await IsRepeatedOperationAsync(access.TenantId, productId, request.OperationId, StockMovementType.Opening, request.InitialStock, note, ct))
            return MapProduct(product);

        if (product.TrackInventory)
            throw new ConflictException("Inventory tracking is already enabled.");

        product.EnableInventory(request.InitialStock, request.MinimumStock);

        var movement = new StockMovement(access.TenantId, product, access.MemberId, StockMovementType.Opening, request.InitialStock, 0, note, operationId: request.OperationId);

        await _movements.AddAsync(movement, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return MapProduct(product);
    }

    public async Task<InventoryProductDto> UpdateMinimumAsync(Guid productId, UpdateMinimumStockRequest request, CancellationToken ct)
    {
        if (request is null) throw new ValidationException("Request is required.");

        var access = await _guard.RequireAsync(ct, MemberRole.Owner, MemberRole.Admin, MemberRole.Manager);
        var product = await GetProductAsync(access.TenantId, productId, ct);

        product.ChangeMinimumStock(request.MinimumStock);

        await _unitOfWork.SaveChangesAsync(ct);

        return MapProduct(product);
    }

    public async Task<InventoryProductDto> MoveAsync(Guid productId, StockMovementRequest request, CancellationToken ct)
    {
        if (request is null || request.OperationId == Guid.Empty)
            throw new ValidationException("A valid stock movement request is required.");

        var access = await _guard.RequireAsync(ct, MemberRole.Owner, MemberRole.Admin, MemberRole.Manager);
        var product = await GetProductAsync(access.TenantId, productId, ct);

        var type = request.Type?.Trim().ToLowerInvariant() switch
        {
            "receipt" => StockMovementType.Receipt,
            "issue" => StockMovementType.Issue,
            "adjustment" => StockMovementType.Adjustment,
            _ => throw new ValidationException("Invalid manual stock movement type.")
        };

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();

        if (type == StockMovementType.Adjustment && note is null)
            throw new ValidationException("An adjustment reason is required.");

        if (note is not null && note.Length > 1000)
            throw new ValidationException("The note cannot exceed 1000 characters.");

        Product.ValidateStockQuantity(request.Quantity, type != StockMovementType.Adjustment);

        if (await IsRepeatedOperationAsync(access.TenantId, productId, request.OperationId, type, request.Quantity, note, ct))
            return MapProduct(product);

        var previousStock = product.StockQuantity;

        switch (type)
        {
            case StockMovementType.Receipt:
                product.ReceiveStock(request.Quantity);
                break;

            case StockMovementType.Issue:
                if (request.Quantity > previousStock)
                    throw new ConflictException($"Insufficient stock for {product.Name}.");

                product.IssueStock(request.Quantity);
                break;

            case StockMovementType.Adjustment:
                product.AdjustStock(request.Quantity);
                break;
        }

        var movement = new StockMovement(access.TenantId, product, access.MemberId, type, request.Quantity, previousStock, note, operationId: request.OperationId);

        await _movements.AddAsync(movement, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return MapProduct(product);
    }

    public async Task<PagedResult<StockMovementDto>> HistoryAsync(Guid productId, PageRequest page, CancellationToken ct)
    {
        var access = await _guard.RequireAsync(ct);

        await GetProductAsync(access.TenantId, productId, ct);

        var result = await _movements.PageAsync(access.TenantId, page, x => x.ProductId == productId, ct);

        return result.Map(x => new StockMovementDto(x.Id, x.ProductId, x.ActorMemberId, x.OrderId, x.OperationId, x.Type.ToString(), x.RequestedQuantity, x.Quantity, x.PreviousStock, x.CurrentStock, x.Note, x.CreatedAt));
    }

    private async Task<bool> IsRepeatedOperationAsync(Guid tenantId, Guid productId, Guid operationId, StockMovementType type, decimal quantity, string? note, CancellationToken ct)
    {
        var result = await _movements.PageAsync(tenantId, new PageRequest(1, 1), x => x.ProductId == productId && x.OperationId == operationId, ct);
        var movement = result.Items.FirstOrDefault();

        if (movement is null) return false;

        if (movement.Type != type || movement.RequestedQuantity != quantity || movement.Note != note)
            throw new ConflictException("The operation ID has already been used for another stock movement.");

        return true;
    }

    private async Task<Product> GetProductAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        var product = await _products.GetAsync(tenantId, id, ct) ?? throw new NotFoundException("Product not found.");

        if (product.Type != ProductType.Physical)
            throw new ConflictException("Inventory is available only for physical products.");

        return product;
    }

    private static InventoryProductDto MapProduct(Product product)
    {
        var status = !product.TrackInventory ? "Untracked"
            : product.StockQuantity == 0 ? "OutOfStock"
            : product.StockQuantity <= product.MinimumStock ? "LowStock"
            : "InStock";

        return new InventoryProductDto(product.Id, product.Sku, product.Name, product.Category, product.Unit, product.Currency, product.CostPrice, product.UnitPrice, product.IsActive, product.TrackInventory, product.StockQuantity, product.MinimumStock, status);
    }
}