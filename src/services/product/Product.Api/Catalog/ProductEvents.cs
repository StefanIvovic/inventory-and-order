using Product.Api.Persistence;
using Product.Contracts;

namespace Product.Api.Catalog;

public static class ProductEvents
{
    public static IEnumerable<object> Created(CatalogProduct product, string tenantId)
    {
        ArgumentNullException.ThrowIfNull(product);
        return [new ProductCreated(product.Id, tenantId, product.Sku, product.Name, product.Description, TenantCurrency.Trim(product.Price), product.Currency, product.Status, product.Version)];
    }

    public static IEnumerable<object> Updated(CatalogProduct product, string tenantId)
    {
        ArgumentNullException.ThrowIfNull(product);
        return [new ProductUpdated(product.Id, tenantId, product.Sku, product.Name, product.Description, TenantCurrency.Trim(product.Price), product.Currency, product.Status, product.Version)];
    }

    public static IEnumerable<object> Archived(CatalogProduct product, string tenantId)
    {
        ArgumentNullException.ThrowIfNull(product);
        return [new ProductArchived(product.Id, tenantId, product.Sku, product.Name, product.Description, TenantCurrency.Trim(product.Price), product.Currency, product.Status, product.Version)];
    }

    public static IEnumerable<object> Restored(CatalogProduct product, string tenantId)
    {
        ArgumentNullException.ThrowIfNull(product);
        return [new ProductRestored(product.Id, tenantId, product.Sku, product.Name, product.Description, TenantCurrency.Trim(product.Price), product.Currency, product.Status, product.Version)];
    }
}
