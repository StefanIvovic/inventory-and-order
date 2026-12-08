using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class StockConcurrencyTests(ContainersFixture containers)
{
    [Fact]
    public async Task ConcurrentReceiptsKeepEveryTotalEqualToItsEntries()
    {
        await using var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        var operatorId = await StaffAsync(app, Inventory.Api.Authorization.InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var north = await WarehouseAsync(app, "North");
        var south = await WarehouseAsync(app, "South");

        await Task.WhenAll(Enumerable.Range(1, 20).Select(i => ReceivedAsync(app, operatorId, product, i % 2 == 0 ? north : south, i)));

        Assert.Equal(20L, await EntryCountAsync(app));
        Assert.Equal("SKU-1|NORTH|110", await LevelAsync(app, product, north));
        Assert.Equal("SKU-1|SOUTH|100", await LevelAsync(app, product, south));
        Assert.Equal("210|20", await ProductStockAsync(app, product));
        Assert.Equal(0L, await app.ScalarAsync<long>(
            """
            SELECT count(*) FROM stock_levels l
            WHERE l."OnHand" <> (SELECT coalesce(sum(e."Quantity"), 0) FROM stock_entries e WHERE e."ProductId" = l."ProductId" AND e."WarehouseId" = l."WarehouseId")
               OR l."OnHand" <> (SELECT e."OnHandAfter" FROM stock_entries e WHERE e."ProductId" = l."ProductId" AND e."WarehouseId" = l."WarehouseId" ORDER BY e."Sequence" DESC LIMIT 1)
            """));
    }
}
