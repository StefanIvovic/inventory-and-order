using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public static class StockApi
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<Guid> ProductAsync(InventoryApp app, string sku = "SKU-1", bool active = true, string tenant = Tenant, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        var product = Guid.NewGuid();
        name ??= $"Name {sku}";
        await app.InvokeAsync(tenant, ProductCopyEventTests.Event("created", product, 1, sku, name, tenant));
        if (!active)
        {
            await app.InvokeAsync(tenant, ProductCopyEventTests.Event("archived", product, 2, sku, name, tenant));
        }

        return product;
    }

    public static async Task<Guid> WarehouseAsync(InventoryApp app, string code, bool active = true, string tenant = Tenant)
    {
        ArgumentNullException.ThrowIfNull(app);
        await InsertAsync(app, code, active: active, tenant: tenant);
        return await app.ScalarAsync<Guid>("SELECT \"Id\" FROM warehouses WHERE \"TenantId\" = @tenant AND \"Code\" = @code", ("tenant", tenant), ("code", code));
    }

    public static Task<HttpResponseMessage> ReceiveAsync(InventoryApp app, Guid caller, object body, string? key, string tenant = Tenant) =>
        PostAsync(app, "/stock/receipts", caller, body, key, tenant);

    public static Task<HttpResponseMessage> AdjustAsync(InventoryApp app, Guid caller, object body, string? key, string tenant = Tenant) =>
        PostAsync(app, "/stock/adjustments", caller, body, key, tenant);

    private static async Task<HttpResponseMessage> PostAsync(InventoryApp app, string path, Guid caller, object body, string? key, string tenant)
    {
        ArgumentNullException.ThrowIfNull(app);
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", InventoryApp.StaffToken(caller, tenant));
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        }

        request.Content = JsonContent.Create(body);
        return await client.SendAsync(request, Cancellation);
    }

    public static async Task<(Guid EntryId, long OnHand)> ReceivedAsync(InventoryApp app, Guid caller, Guid product, Guid warehouse, long quantity)
    {
        var response = await ReceiveAsync(app, caller, new { productId = product, warehouseId = warehouse, quantity }, Guid.NewGuid().ToString());
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancellation));
        var json = await JsonAsync(response);
        return (json.GetProperty("entryId").GetGuid(), json.GetProperty("onHand").GetInt64());
    }

    public static Task<string?> LevelAsync(InventoryApp app, Guid product, Guid warehouse) =>
        app.ScalarAsync<string>(
            "SELECT \"NormalizedSku\" || '|' || \"NormalizedWarehouseCode\" || '|' || \"OnHand\" FROM stock_levels WHERE \"ProductId\" = @product AND \"WarehouseId\" = @warehouse",
            ("product", product), ("warehouse", warehouse));

    public static Task<string?> ProductStockAsync(InventoryApp app, Guid product) =>
        app.ScalarAsync<string>(
            "SELECT \"OnHand\" || '|' || \"Version\" FROM product_stock WHERE \"ProductId\" = @product",
            ("product", product));

    public static Task<long> EntryCountAsync(InventoryApp app) =>
        app.ScalarAsync<long>("SELECT count(*) FROM stock_entries");
}
