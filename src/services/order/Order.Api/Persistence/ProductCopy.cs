using BuildingBlocks.Core.Tenancy;

namespace Order.Api.Persistence;

public sealed class ProductCopy : ITenantOwned
{
    public const int SkuMaxLength = 64;
    public const int NameMaxLength = 200;
    public const int CurrencyLength = 3;

    private ProductCopy()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid ProductId { get; private set; }

    public string? Sku { get; private set; }

    public string? Name { get; private set; }

    public decimal? Price { get; private set; }

    public string? Currency { get; private set; }

    public bool IsActive { get; private set; }

    public long Version { get; private set; }

    public long Available { get; private set; }

    public long StockVersion { get; private set; }

    public bool IsKnown => Sku is not null && Name is not null && Price is not null && Currency is not null;

    public static ProductCopy Unknown(Guid productId) => new() { ProductId = productId };

    public bool ApplyProduct(string sku, string name, decimal price, string currency, bool isActive, long version)
    {
        if (version <= Version)
        {
            return false;
        }

        Sku = sku;
        Name = name;
        Price = price;
        Currency = currency;
        IsActive = isActive;
        Version = version;
        return true;
    }

    public bool ApplyAvailability(long available, long version)
    {
        if (version <= StockVersion)
        {
            return false;
        }

        Available = available;
        StockVersion = version;
        return true;
    }

    public bool IsOrderable(int quantity) => IsKnown && IsActive && quantity > 0 && Available >= quantity;
}
