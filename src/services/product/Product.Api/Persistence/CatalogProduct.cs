using BuildingBlocks.Core.Tenancy;
using Product.Api.Catalog;

namespace Product.Api.Persistence;

public sealed class CatalogProduct : ITenantOwned
{
    public const int SkuMaxLength = 64;
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const decimal MaxPrice = 999_999_999_999_999.9999m;

    private CatalogProduct()
    {
    }

    public Guid Id { get; private set; }

    public string TenantId { get; private set; } = string.Empty;

    public string Sku { get; private set; } = string.Empty;

    public string NormalizedSku { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string NormalizedName { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    public Guid StatusId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long Version { get; private set; }

    public long Available { get; private set; }

    public long StockVersion { get; private set; }

    public bool IsActive => StatusId == ProductStatuses.ActiveValue.Id;

    public string Status => ProductStatuses.CodeOf(StatusId);

    public static string Normalize(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Trim().ToUpperInvariant();
    }

    public static CatalogProduct Create(string sku, string name, string? description, string currency, decimal price, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        var product = new CatalogProduct
        {
            Id = Guid.CreateVersion7(),
            Sku = sku,
            NormalizedSku = Normalize(sku),
            StatusId = ProductStatuses.ActiveValue.Id,
            CreatedAt = now,
            Version = 1,
        };
        product.Apply(name, description, currency, price, now);
        return product;
    }

    public bool Edit(string name, string? description, string currency, decimal price, DateTimeOffset now)
    {
        if (!IsActive)
        {
            throw ProductErrors.Archived();
        }

        var cleanName = name.Trim();
        var cleanDescription = Clean(description);
        if (Name == cleanName && Description == cleanDescription && Currency == currency && Price == price)
        {
            return false;
        }

        Apply(name, description, currency, price, now);
        Version++;
        return true;
    }

    public bool ApplyStock(long available, long version)
    {
        if (version <= StockVersion)
        {
            return false;
        }

        Available = available;
        StockVersion = version;
        return true;
    }

    public bool Archive(DateTimeOffset now) => SetStatus(ProductStatuses.ArchivedValue.Id, now);

    public bool Restore(DateTimeOffset now) => SetStatus(ProductStatuses.ActiveValue.Id, now);

    private void Apply(string name, string? description, string currency, decimal price, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        Name = name.Trim();
        NormalizedName = Normalize(name);
        Description = Clean(description);
        Currency = currency;
        Price = price;
        UpdatedAt = now;
    }

    private bool SetStatus(Guid statusId, DateTimeOffset now)
    {
        if (StatusId == statusId)
        {
            return false;
        }

        StatusId = statusId;
        UpdatedAt = now;
        Version++;
        return true;
    }

    private static string? Clean(string? description) => string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
