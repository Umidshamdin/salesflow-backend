using SalesFlow.Domain.Common;
using SalesFlow.Domain.Enums;
using SalesFlow.Domain.Exceptions;

namespace SalesFlow.Domain.Entities;

public sealed class StockMovement : TenantEntity
{
    public Guid ProductId { get; private set; }
    public Guid ActorMemberId { get; private set; }
    public Guid? OrderId { get; private set; }
    public Guid? OperationId { get; private set; }
    public StockMovementType Type { get; private set; }
    public decimal RequestedQuantity { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal PreviousStock { get; private set; }
    public decimal CurrentStock { get; private set; }
    public string? Note { get; private set; }

    private StockMovement() { }

    public StockMovement(Guid tenantId, Product product, Guid actorMemberId, StockMovementType type, decimal requestedQuantity, decimal previousStock, string? note = null, Guid? orderId = null, Guid? operationId = null) : base(tenantId)
    {
        DomainRules.RequiredId(actorMemberId, nameof(ActorMemberId));

        if (product.TenantId != tenantId || !product.TrackInventory)
            throw new DomainException("Invalid inventory product.");

        if (!Enum.IsDefined(type))
            throw new DomainException("Invalid stock movement type.");

        if ((type == StockMovementType.Sale) != orderId.HasValue || orderId == Guid.Empty)
            throw new DomainException("Invalid stock movement order.");

        if ((type != StockMovementType.Sale && !operationId.HasValue) || operationId == Guid.Empty)
            throw new DomainException("Invalid stock operation ID.");

        Product.ValidateStockQuantity(previousStock);
        Product.ValidateStockQuantity(requestedQuantity, type is StockMovementType.Receipt or StockMovementType.Issue or StockMovementType.Sale);

        var expectedStock = type switch
        {
            StockMovementType.Opening => requestedQuantity,
            StockMovementType.Receipt => previousStock + requestedQuantity,
            StockMovementType.Issue or StockMovementType.Sale => previousStock - requestedQuantity,
            StockMovementType.Adjustment => requestedQuantity,
            _ => throw new DomainException("Invalid stock movement.")
        };

        if (product.StockQuantity != expectedStock || (type == StockMovementType.Opening && previousStock != 0))
            throw new DomainException("Stock movement does not match the product balance.");

        ProductId = product.Id;
        ActorMemberId = actorMemberId;
        OrderId = orderId;
        OperationId = operationId;
        Type = type;
        RequestedQuantity = requestedQuantity;
        PreviousStock = previousStock;
        CurrentStock = product.StockQuantity;
        Quantity = CurrentStock - PreviousStock;
        Note = DomainRules.Optional(note, nameof(Note), 1000);
    }
}