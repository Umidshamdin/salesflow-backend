using SalesFlow.Domain.Common;
using SalesFlow.Domain.Enums;
using SalesFlow.Domain.Exceptions;

namespace SalesFlow.Domain.Entities;

public sealed class Product : TenantEntity
{
    public const decimal MaxPrice = 1_000_000_000m;
    public const decimal MaxStock = 1_000_000_000m;

    public string Sku { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public ProductType Type { get; private set; }
    public string? Description { get; private set; }
    public string? Category { get; private set; }
    public string? Barcode { get; private set; }
    public string? Brand { get; private set; }
    public string? Unit { get; private set; }
    public string? Supplier { get; private set; }
    public string? ImageUrl { get; private set; }
    public decimal? CostPrice { get; private set; }
    public decimal UnitPrice { get; private set; }
    public string Currency { get; private set; } = "AZN";
    public bool IsActive { get; private set; }
    public bool TrackInventory { get; private set; }
    public decimal StockQuantity { get; private set; }
    public decimal MinimumStock { get; private set; }
    public Guid InventoryVersion { get; private set; }

    private Product() { }

    public Product(Guid tenantId, string sku, string name, string? description, decimal unitPrice, string currency, ProductType type = ProductType.Unknown, string? category = null, string? barcode = null, string? brand = null, string? unit = null, string? supplier = null, string? imageUrl = null, decimal? costPrice = null) : base(tenantId)
    {
        SetDetails(sku, name, description, unitPrice, currency);
        SetProfile(type, category, barcode, brand, unit, supplier, imageUrl, costPrice);
        IsActive = true;
        InventoryVersion = Guid.NewGuid();
    }

    public void Update(string sku, string name, string? description, decimal unitPrice, string currency)
    {
        EnsureActive();
        if (CostPrice.HasValue && Currency != DomainRules.Currency(currency))
            throw new DomainException("Use the product profile to change the currency and cost price.");

        SetDetails(sku, name, description, unitPrice, currency);
        MarkChanged();
    }

    public void UpdateProfile(string sku, string name, string? description, decimal unitPrice, string currency, ProductType type, string? category, string? barcode, string? brand, string? unit, string? supplier, string? imageUrl, decimal? costPrice)
    {
        EnsureActive();

        if (TrackInventory && type != ProductType.Physical)
            throw new DomainException("An inventory-tracked product must remain a physical product.");

        if (TrackInventory && Unit != DomainRules.Optional(unit, nameof(Unit), 40))
            throw new DomainException("The unit cannot be changed after inventory tracking is enabled.");

        SetDetails(sku, name, description, unitPrice, currency);
        SetProfile(type, category, barcode, brand, unit, supplier, imageUrl, costPrice);
        MarkChanged();
    }

    public void EnableInventory(decimal initialStock, decimal minimumStock)
    {
        EnsureActive();

        if (Type != ProductType.Physical) throw new DomainException("Inventory is available only for physical products.");
        if (TrackInventory) throw new DomainException("Inventory tracking is already enabled.");

        ValidateStockQuantity(initialStock);
        ValidateStockQuantity(minimumStock);

        TrackInventory = true;
        StockQuantity = initialStock;
        MinimumStock = minimumStock;

        MarkChanged();
    }

    public void ChangeMinimumStock(decimal minimumStock)
    {
        EnsureActive();
        EnsureInventory();
        ValidateStockQuantity(minimumStock);

        MinimumStock = minimumStock;

        MarkChanged();
    }

    public void ReceiveStock(decimal quantity)
    {
        EnsureActive();
        EnsureInventory();
        ValidateStockQuantity(quantity, true);

        var next = StockQuantity + quantity;
        ValidateStockQuantity(next);

        StockQuantity = next;

        MarkChanged();
    }

    public void IssueStock(decimal quantity)
    {
        EnsureActive();
        EnsureInventory();
        RemoveStock(quantity);
    }

    public void AdjustStock(decimal quantity)
    {
        EnsureActive();
        EnsureInventory();
        ValidateStockQuantity(quantity);

        StockQuantity = quantity;

        MarkChanged();
    }

    public bool DeductForFulfillment(decimal quantity)
    {
        if (!TrackInventory)
        {
            InventoryVersion = Guid.NewGuid();
            return false;
        }

        EnsureInventory();
        RemoveStock(quantity);

        return true;
    }

    public void Activate()
    {
        if (IsActive) return;

        IsActive = true;

        MarkChanged();
    }

    public void Archive()
    {
        if (!IsActive) throw new DomainException("Product is already archived.");

        IsActive = false;

        MarkChanged();
    }

    public static void ValidateStockQuantity(decimal value, bool positive = false)
    {
        if (value < 0 || value > MaxStock || value != decimal.Round(value, 3) || (positive && value == 0))
            throw new DomainException("Invalid stock quantity. A maximum of three decimal places is allowed.");
    }

    private void RemoveStock(decimal quantity)
    {
        ValidateStockQuantity(quantity, true);

        if (quantity > StockQuantity)
            throw new DomainException("Insufficient stock.");

        StockQuantity -= quantity;

        MarkChanged();
    }

    private void EnsureInventory()
    {
        if (!TrackInventory || Type != ProductType.Physical)
            throw new DomainException("Inventory tracking is not enabled.");
    }

    private void EnsureActive()
    {
        if (!IsActive) throw new DomainException("Archived product cannot be edited.");
    }

    private void MarkChanged()
    {
        InventoryVersion = Guid.NewGuid();
        Touch();
    }

    private void SetDetails(string sku, string name, string? description, decimal unitPrice, string currency)
    {
        ValidatePrice(unitPrice, nameof(UnitPrice));

        Sku = DomainRules.Required(sku, nameof(Sku), 40).ToUpperInvariant();
        Name = DomainRules.Required(name, nameof(Name), 200);
        Description = DomainRules.Optional(description, nameof(Description), 2000);
        UnitPrice = unitPrice;
        Currency = DomainRules.Currency(currency);
    }

    private void SetProfile(ProductType type, string? category, string? barcode, string? brand, string? unit, string? supplier, string? imageUrl, decimal? costPrice)
    {
        if (!Enum.IsDefined(type)) throw new DomainException("Invalid product type.");
        if (costPrice.HasValue) ValidatePrice(costPrice.Value, nameof(CostPrice));

        Type = type;
        Category = DomainRules.Optional(category, nameof(Category), 120);
        Barcode = DomainRules.Optional(barcode, nameof(Barcode), 64);
        Brand = DomainRules.Optional(brand, nameof(Brand), 120);
        Unit = DomainRules.Optional(unit, nameof(Unit), 40);
        Supplier = DomainRules.Optional(supplier, nameof(Supplier), 200);
        ImageUrl = DomainRules.Optional(imageUrl, nameof(ImageUrl), 1000);
        CostPrice = costPrice;

        if (ImageUrl is not null && (!Uri.TryCreate(ImageUrl, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)))
            throw new DomainException("Invalid product image URL.");
    }

    private static void ValidatePrice(decimal value, string field)
    {
        if (value < 0 || value > MaxPrice || value != decimal.Round(value, 2))
            throw new DomainException($"{field} must be between 0 and {MaxPrice} and have at most two decimal places.");
    }
}