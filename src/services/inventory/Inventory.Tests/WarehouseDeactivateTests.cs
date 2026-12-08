using System.Net;
using Inventory.Api.Authorization;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class WarehouseDeactivateTests(ContainersFixture containers)
{
    [Fact]
    public async Task AnEmptyWarehouseIsDeactivatedAndARepeatChangesNothing()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var id = await CreateAsync(app, manager, "Main-1");

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Post, manager, $"/warehouses/{id}/deactivate")).StatusCode);
        var updatedAt = await app.ScalarAsync<DateTime>("SELECT \"UpdatedAt\" FROM warehouses WHERE \"Id\" = @id", ("id", id));
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Post, manager, $"/warehouses/{id}/deactivate")).StatusCode);

        Assert.Equal(updatedAt, await app.ScalarAsync<DateTime>("SELECT \"UpdatedAt\" FROM warehouses WHERE \"Id\" = @id", ("id", id)));
        var item = await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, $"/warehouses/{id}"));
        Assert.Equal(
            "inactive|False|False",
            $"{item.GetProperty("status")}|{item.GetProperty("actions").GetProperty("canEdit")}|{item.GetProperty("actions").GetProperty("canDeactivate")}");
    }

    [Fact]
    public async Task AWarehouseHoldingStockIsRefusedUntilItIsEmpty()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var id = await CreateAsync(app, manager, "Main-1");
        var product = await ProductAsync(app);
        await ReceivedAsync(app, manager, product, id, 3);

        await AssertProblemAsync(
            await SendAsync(app, HttpMethod.Post, manager, $"/warehouses/{id}/deactivate"),
            HttpStatusCode.UnprocessableEntity,
            "warehouse-has-stock");
        Assert.Equal("active", (await JsonAsync(await SendAsync(app, HttpMethod.Get, manager, $"/warehouses/{id}"))).GetProperty("status").GetString());

        await AdjustAsync(app, manager, new { productId = product, warehouseId = id, quantity = -3, reason = "lost" }, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Post, manager, $"/warehouses/{id}/deactivate")).StatusCode);
    }

    [Fact]
    public async Task AnInactiveWarehouseRefusesReceiptsAndEdits()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var id = await CreateAsync(app, manager, "Main-1");
        var product = await ProductAsync(app);
        await SendAsync(app, HttpMethod.Post, manager, $"/warehouses/{id}/deactivate");

        await AssertProblemAsync(
            await ReceiveAsync(app, manager, new { productId = product, warehouseId = id, quantity = 1 }, Guid.NewGuid().ToString()),
            HttpStatusCode.Conflict,
            "warehouse-inactive");
        await AssertProblemAsync(
            await SendAsync(app, HttpMethod.Put, manager, $"/warehouses/{id}", new { name = "North hall", address = "Quay 7" }),
            HttpStatusCode.Conflict,
            "warehouse-inactive");
        Assert.Equal("Name Main-1", await app.ScalarAsync<string>("SELECT \"Name\" FROM warehouses WHERE \"Id\" = @id", ("id", id)));
    }

    [Fact]
    public async Task AnUnknownOrAnotherTenantsWarehouseIsNotFound()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var other = await StaffAsync(app, tenant: "globex");
        var theirs = await CreateAsync(app, other, "G", tenant: "globex");

        foreach (var id in new[] { Guid.NewGuid(), theirs })
        {
            await AssertProblemAsync(await SendAsync(app, HttpMethod.Post, manager, $"/warehouses/{id}/deactivate"), HttpStatusCode.NotFound, "not-found");
        }

        Assert.Equal("active", (await JsonAsync(await SendAsync(app, HttpMethod.Get, other, $"/warehouses/{theirs}", tenant: "globex"))).GetProperty("status").GetString());
    }

    [Theory]
    [InlineData(InventoryRoles.Viewer)]
    [InlineData(InventoryRoles.Operator)]
    public async Task ViewerAndOperatorCannotDeactivate(string role)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var user = await StaffAsync(app, role);
        var id = await CreateAsync(app, manager, "Main-1");

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Post, user, $"/warehouses/{id}/deactivate"), HttpStatusCode.Forbidden, "permission-denied");
        var item = await JsonAsync(await SendAsync(app, HttpMethod.Get, user, $"/warehouses/{id}"));
        Assert.Equal("active|False", $"{item.GetProperty("status")}|{item.GetProperty("actions").GetProperty("canDeactivate")}");
    }

    [Fact]
    public async Task ARacingReceiptAndDeactivationNeverLeaveStockInAnInactiveWarehouse()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var product = await ProductAsync(app);

        for (var round = 0; round < 10; round++)
        {
            var id = await CreateAsync(app, manager, $"W-{round}");

            var receipt = ReceiveAsync(app, manager, new { productId = product, warehouseId = id, quantity = 1 }, Guid.NewGuid().ToString());
            var deactivation = SendAsync(app, HttpMethod.Post, manager, $"/warehouses/{id}/deactivate");
            await Task.WhenAll(receipt, deactivation);

            var outcome = $"{(int)(await receipt).StatusCode}|{(int)(await deactivation).StatusCode}";
            Assert.True(outcome is "201|422" or "409|204", outcome);
            Assert.Equal(0L, await app.ScalarAsync<long>(
                "SELECT count(*) FROM stock_levels l JOIN warehouses w ON w.\"Id\" = l.\"WarehouseId\" WHERE w.\"Id\" = @id AND w.\"StatusId\" <> @active AND l.\"OnHand\" > 0",
                ("id", id), ("active", Inventory.Api.Stock.WarehouseStatuses.ActiveValue.Id)));
        }
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
