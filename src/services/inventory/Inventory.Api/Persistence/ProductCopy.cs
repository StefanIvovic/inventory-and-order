using BuildingBlocks.Core.Tenancy;

namespace Inventory.Api.Persistence;

public sealed class ProductCopy : ITenantOwned
{
    public const int SkuMaxLength = 64;
    public const int NameMaxLength = 200;

    private ProductCopy()
    {
    }

    public string TenantId { get; private set; } = string.Empty;

    public Guid ProductId { get; private set; }

    public string Sku { get; private set; } = string.Empty;

    public string NormalizedSku { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public long Version { get; private set; }

    public static ProductCopy Create(Guid productId, long version, string sku, string name, bool isActive)
    {
        var copy = new ProductCopy { ProductId = productId };
        copy.Set(version, sku, name, isActive);
        return copy;
    }

    public bool Apply(long version, string sku, string name, bool isActive)
    {
        if (version <= Version)
        {
            return false;
        }

        Set(version, sku, name, isActive);
        return true;
    }

    private void Set(long version, string sku, string name, bool isActive)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Sku = sku.Trim();
        NormalizedSku = Normalize(sku);
        Name = name.Trim();
        NormalizedName = Normalize(name);
        IsActive = isActive;
        Version = version;
    }

    private static string Normalize(string value) => value.Trim().ToUpperInvariant();
}
