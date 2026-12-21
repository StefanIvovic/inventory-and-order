using System.Net;
using Inventory.Api.Authorization;
using Inventory.Api.Stock;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class AdjustStockTests(ContainersFixture containers)
{
    [Fact]
    public async Task AnAdjustmentMovesOnHandEitherWayAndRecordsTheReason()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, product, warehouse, 10);

        var down = await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -3, reason = "damaged" }, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Created, down.StatusCode);
        var answer = await JsonAsync(down);
        Assert.Equal(7, answer.GetProperty("onHand").GetInt64());
        Assert.Equal(
            $"{StockEntryKinds.AdjustedValue.Id}|-3|{AdjustmentReasons.DamagedValue.Id}|7|{operatorId}",
            await app.ScalarAsync<string>(
                "SELECT \"KindId\" || '|' || \"Quantity\" || '|' || \"ReasonId\" || '|' || \"OnHandAfter\" || '|' || \"UserId\" FROM stock_entries WHERE \"Id\" = @id",
                ("id", answer.GetProperty("entryId").GetGuid())));

        var up = await JsonAsync(await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 2, reason = "count-correction" }, Guid.NewGuid().ToString()));

        Assert.Equal(9, up.GetProperty("onHand").GetInt64());
        Assert.Equal("SKU-1|MAIN-1|9", await LevelAsync(app, product, warehouse));
        Assert.Equal("9|3", await ProductStockAsync(app, product));
    }

    [Fact]
    public async Task APositiveAdjustmentStartsALevelThatDidNotExist()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");

        var response = await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 4, reason = "other" }, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("SKU-1|MAIN-1|4", await LevelAsync(app, product, warehouse));
    }

    [Fact]
    public async Task AnAdjustmentCannotTakeOnHandBelowWhatIsReserved()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, product, warehouse, 5);
        await app.ExecuteAsync("UPDATE product_stock SET \"Reserved\" = 3 WHERE \"ProductId\" = @product", ("product", product));

        var refused = await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -3, reason = "lost" }, Guid.NewGuid().ToString());

        await AssertProblemAsync(refused, HttpStatusCode.UnprocessableEntity, StockErrors.StockReserved);
        Assert.Equal(3L, (await JsonAsync(refused)).GetProperty("reserved").GetInt64());
        Assert.Equal("SKU-1|MAIN-1|5", await LevelAsync(app, product, warehouse));
        Assert.Equal("5|1", await ProductStockAsync(app, product));
        Assert.Equal(1L, await EntryCountAsync(app));

        var accepted = await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -2, reason = "lost" }, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        Assert.Equal("3|2", await ProductStockAsync(app, product));
    }

    [Fact]
    public async Task GoingBelowZeroIsRefusedAndChangesNothing()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var empty = await WarehouseAsync(app, "Empty-1");
        await ReceivedAsync(app, operatorId, product, warehouse, 2);

        await AssertProblemAsync(
            await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -3, reason = "lost" }, Guid.NewGuid().ToString()),
            HttpStatusCode.UnprocessableEntity,
            "stock-below-zero");
        await AssertProblemAsync(
            await AdjustAsync(app, operatorId, new { productId = product, warehouseId = empty, quantity = -1, reason = "lost" }, Guid.NewGuid().ToString()),
            HttpStatusCode.UnprocessableEntity,
            "stock-below-zero");

        Assert.Equal("SKU-1|MAIN-1|2", await LevelAsync(app, product, warehouse));
        Assert.Null(await LevelAsync(app, product, empty));
        Assert.Equal("2|1", await ProductStockAsync(app, product));
        Assert.Equal(1L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task AnAdjustmentToExactlyZeroIsAllowed()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, product, warehouse, 2);

        var response = await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -2, reason = "lost" }, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("0|2", await ProductStockAsync(app, product));
    }

    public static TheoryData<string, object> Invalid => new()
    {
        { "quantity", new { productId = Guid.NewGuid(), warehouseId = Guid.NewGuid(), quantity = 0, reason = "lost" } },
        { "quantity", new { productId = Guid.NewGuid(), warehouseId = Guid.NewGuid(), quantity = -1.5, reason = "lost" } },
        { "reason", new { productId = Guid.NewGuid(), warehouseId = Guid.NewGuid(), quantity = 1 } },
        { "reason", new { productId = Guid.NewGuid(), warehouseId = Guid.NewGuid(), quantity = 1, reason = "" } },
        { "reason", new { productId = Guid.NewGuid(), warehouseId = Guid.NewGuid(), quantity = 1, reason = "stolen" } },
        { "productId", new { productId = Guid.Empty, warehouseId = Guid.NewGuid(), quantity = 1, reason = "lost" } },
        { "warehouseId", new { productId = Guid.NewGuid(), warehouseId = Guid.Empty, quantity = 1, reason = "lost" } },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task InvalidFieldsAreValidationErrors(string field, object body)
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);

        await AssertValidationAsync(await AdjustAsync(app, operatorId, body, Guid.NewGuid().ToString()), field);
        Assert.Equal(0L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task AnArchivedProductCanStillGoDown()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, product, warehouse, 5);
        await app.InvokeAsync(Tenant, ProductCopyEventTests.Event("archived", product, 2, "SKU-1", "Name SKU-1"));

        var response = await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = -5, reason = "other" }, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("0|2", await ProductStockAsync(app, product));
    }

    [Fact]
    public async Task AnInactiveWarehouseIsRefused()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1", active: false);

        await AssertProblemAsync(
            await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 1, reason = "other" }, Guid.NewGuid().ToString()),
            HttpStatusCode.Conflict,
            "warehouse-inactive");
        Assert.Equal(0L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task AnUnknownOrAnotherTenantsProductOrWarehouseIsNotFound()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var theirProduct = await ProductAsync(app, tenant: "globex");
        var theirWarehouse = await WarehouseAsync(app, "Main-1", tenant: "globex");

        foreach (var (productId, warehouseId) in new[] { (Guid.NewGuid(), warehouse), (theirProduct, warehouse), (product, Guid.NewGuid()), (product, theirWarehouse) })
        {
            await AssertProblemAsync(
                await AdjustAsync(app, operatorId, new { productId, warehouseId, quantity = 1, reason = "other" }, Guid.NewGuid().ToString()),
                HttpStatusCode.NotFound,
                "not-found");
        }

        Assert.Equal(0L, await EntryCountAsync(app));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-uuid")]
    public async Task AMissingOrMalformedKeyIsRefused(string? key)
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");

        await AssertProblemAsync(
            await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 1, reason = "other" }, key),
            HttpStatusCode.BadRequest,
            "idempotency-key-missing");
    }

    [Fact]
    public async Task ARepeatWithTheSameKeyAndBodyAnswersTheOriginal()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var key = Guid.NewGuid().ToString();
        var body = new { productId = product, warehouseId = warehouse, quantity = 5, reason = "count-correction" };
        var first = await JsonAsync(await AdjustAsync(app, operatorId, body, key));

        var repeat = await AdjustAsync(app, operatorId, body, key);

        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        var answer = await JsonAsync(repeat);
        Assert.Equal(first.GetProperty("entryId").GetGuid(), answer.GetProperty("entryId").GetGuid());
        Assert.Equal(5, answer.GetProperty("onHand").GetInt64());
        Assert.Equal(1L, await EntryCountAsync(app));
    }

    [Theory]
    [InlineData(6, "count-correction")]
    [InlineData(5, "other")]
    public async Task TheSameKeyWithAnotherBodyIsRefused(long quantity, string reason)
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var key = Guid.NewGuid().ToString();
        await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 5, reason = "count-correction" }, key);

        await AssertProblemAsync(
            await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity, reason }, key),
            HttpStatusCode.UnprocessableEntity,
            "idempotency-key-reused");
        Assert.Equal(1L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task AReceiptKeyCannotBeReusedForAnAdjustment()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var key = Guid.NewGuid().ToString();
        await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 5 }, key);

        await AssertProblemAsync(
            await AdjustAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 5, reason = "other" }, key),
            HttpStatusCode.UnprocessableEntity,
            "idempotency-key-reused");
        Assert.Equal(1L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task TwoIdenticalSubmissionsAtTheSameTimeRecordOneEntry()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, product, warehouse, 5);
        var key = Guid.NewGuid().ToString();
        var body = new { productId = product, warehouseId = warehouse, quantity = -4, reason = "damaged" };

        var responses = await Task.WhenAll(AdjustAsync(app, operatorId, body, key), AdjustAsync(app, operatorId, body, key));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Created], responses.Select(r => r.StatusCode).Order());
        Assert.Equal(2L, await EntryCountAsync(app));
        Assert.Equal("1|2", await ProductStockAsync(app, product));
    }

    [Fact]
    public async Task AViewerCannotAdjust()
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, InventoryRoles.Viewer);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");

        await AssertProblemAsync(
            await AdjustAsync(app, viewer, new { productId = product, warehouseId = warehouse, quantity = 1, reason = "other" }, Guid.NewGuid().ToString()),
            HttpStatusCode.Forbidden,
            "permission-denied");
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
