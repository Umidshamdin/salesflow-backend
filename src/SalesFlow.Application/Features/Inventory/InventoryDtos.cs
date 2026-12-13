namespace SalesFlow.Application.Features.Inventory;

public sealed record EnableInventoryRequest(Guid OperationId, decimal InitialStock, decimal MinimumStock);

public sealed record UpdateMinimumStockRequest(decimal MinimumStock);

public sealed record StockMovementRequest(Guid OperationId, string Type, decimal Quantity, string? Note = null);

public sealed record InventoryProductDto(Guid Id, string Sku, string Name, string? Category, string? Unit, string Currency, decimal? CostPrice, decimal UnitPrice, bool IsActive, bool TrackInventory, decimal StockQuantity, decimal MinimumStock, string StockStatus);

public sealed record StockMovementDto(Guid Id, Guid ProductId, Guid ActorMemberId, Guid? OrderId, Guid? OperationId, string Type, decimal RequestedQuantity, decimal Quantity, decimal PreviousStock, decimal CurrentStock, string? Note, DateTime CreatedAt);

public sealed record InventoryCurrencyDto(string Currency, decimal KnownCostValue, decimal SaleValue, int ProductsWithoutCost);

public sealed record InventorySummaryDto(int TotalPhysicalProducts, int TrackedProducts, int UntrackedProducts, int LowStockProducts, int OutOfStockProducts, IReadOnlyList<InventoryCurrencyDto> ByCurrency);