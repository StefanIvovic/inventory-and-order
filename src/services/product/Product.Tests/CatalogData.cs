namespace Product.Tests;

public static class CatalogData
{
    public const string ActiveStatus =
        "(SELECT v.\"Id\" FROM lookup_values v JOIN lookup_types t ON v.\"LookupTypeId\" = t.\"Id\" WHERE t.\"Code\" = 'product-status' AND v.\"Code\" = 'active')";

    public static async Task AddCurrencyAsync(ProductApp app, string tenant, string code, string name = "Currency", int minorUnits = 2) =>
        await app.ExecuteAsync(
            "INSERT INTO tenant_currencies (\"TenantId\", \"Code\", \"Name\", \"MinorUnits\", \"CreatedAt\") VALUES (@tenant, @code, @name, @units, now()) ON CONFLICT DO NOTHING",
            ("tenant", tenant), ("code", code), ("name", name), ("units", (short)minorUnits));

    public static async Task ArchiveAsync(ProductApp app, Guid product) =>
        await app.ExecuteAsync(
            "UPDATE products SET \"StatusId\" = (SELECT v.\"Id\" FROM lookup_values v WHERE v.\"Code\" = 'archived') WHERE \"Id\" = @id",
            ("id", product));

    public static async Task StockAllAsync(ProductApp app) =>
        await app.ExecuteAsync("UPDATE products SET \"Available\" = 1, \"StockVersion\" = 1");

    public static async Task InsertProductAsync(ProductApp app, string tenant, string sku, string currency, decimal price) =>
        await app.ExecuteAsync(
            $"INSERT INTO products (\"Id\", \"TenantId\", \"Sku\", \"NormalizedSku\", \"Name\", \"NormalizedName\", \"Description\", \"Currency\", \"Price\", \"StatusId\", \"CreatedAt\", \"UpdatedAt\") VALUES (gen_random_uuid(), @tenant, @sku, upper(@sku), @sku, upper(@sku), NULL, @currency, @price, {ActiveStatus}, now(), now())",
            ("tenant", tenant), ("sku", sku), ("currency", currency), ("price", price));
}
