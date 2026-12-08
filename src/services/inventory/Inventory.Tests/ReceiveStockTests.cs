using System.Net;
using Inventory.Api.Authorization;
using Inventory.Api.Stock;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class ReceiveStockTests(ContainersFixture containers)
{
    [Fact]
    public async Task AReceiptRecordsAnEntryAndAnswersTheWarehouseOnHand()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app, "Sku-1");
        var warehouse = await WarehouseAsync(app, "Main-1");

        var response = await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 5 }, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var first = await JsonAsync(response);
        Assert.Equal(5, first.GetProperty("onHand").GetInt64());
        var (_, onHand) = await ReceivedAsync(app, operatorId, product, warehouse, 3);
        Assert.Equal(8, onHand);
        Assert.Equal("SKU-1|MAIN-1|8", await LevelAsync(app, product, warehouse));
        Assert.Equal("8|2", await ProductStockAsync(app, product));
        Assert.Equal(
            $"{StockEntryKinds.ReceivedValue.Id}|5||5|{operatorId}",
            await app.ScalarAsync<string>(
                "SELECT \"KindId\" || '|' || \"Quantity\" || '|' || coalesce(\"ReasonId\"::text, '') || '|' || \"OnHandAfter\" || '|' || \"UserId\" FROM stock_entries WHERE \"Id\" = @id",
                ("id", first.GetProperty("entryId").GetGuid())));
    }

    public static TheoryData<string, object> Invalid => new()
    {
        { "quantity", new { productId = Guid.NewGuid(), warehouseId = Guid.NewGuid(), quantity = 0 } },
        { "quantity", new { productId = Guid.NewGuid(), warehouseId = Guid.NewGuid(), quantity = -1 } },
        { "productId", new { productId = Guid.Empty, warehouseId = Guid.NewGuid(), quantity = 1 } },
        { "warehouseId", new { productId = Guid.NewGuid(), warehouseId = Guid.Empty, quantity = 1 } },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task InvalidFieldsAreValidationErrors(string field, object body)
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);

        await AssertValidationAsync(await ReceiveAsync(app, operatorId, body, Guid.NewGuid().ToString()), field);
        Assert.Equal(0L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task AFractionalQuantityIsRefused()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);

        await AssertValidationAsync(
            await ReceiveAsync(app, operatorId, new { productId = Guid.NewGuid(), warehouseId = Guid.NewGuid(), quantity = 1.5 }, Guid.NewGuid().ToString()),
            "quantity");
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
                await ReceiveAsync(app, operatorId, new { productId, warehouseId, quantity = 1 }, Guid.NewGuid().ToString()),
                HttpStatusCode.NotFound,
                "not-found");
        }

        Assert.Equal(0L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task AnArchivedProductIsRefused()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app, active: false);
        var warehouse = await WarehouseAsync(app, "Main-1");

        await AssertProblemAsync(
            await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 1 }, Guid.NewGuid().ToString()),
            HttpStatusCode.Conflict,
            "product-archived");
        Assert.Equal(0L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task AnInactiveWarehouseIsRefused()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1", active: false);

        await AssertProblemAsync(
            await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 1 }, Guid.NewGuid().ToString()),
            HttpStatusCode.Conflict,
            "warehouse-inactive");
        Assert.Equal(0L, await EntryCountAsync(app));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-uuid")]
    public async Task AMissingOrMalformedKeyIsRefused(string? key)
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");

        await AssertProblemAsync(
            await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 1 }, key),
            HttpStatusCode.BadRequest,
            "idempotency-key-missing");
        Assert.Equal(0L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task ARepeatWithTheSameKeyAndBodyAnswersTheOriginal()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var key = Guid.NewGuid().ToString();
        var body = new { productId = product, warehouseId = warehouse, quantity = 5 };
        var first = await JsonAsync(await ReceiveAsync(app, operatorId, body, key));
        await ReceivedAsync(app, operatorId, product, warehouse, 2);

        var repeat = await ReceiveAsync(app, operatorId, body, key);

        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        var answer = await JsonAsync(repeat);
        Assert.Equal(first.GetProperty("entryId").GetGuid(), answer.GetProperty("entryId").GetGuid());
        Assert.Equal(5, answer.GetProperty("onHand").GetInt64());
        Assert.Equal(2L, await EntryCountAsync(app));
        Assert.Equal("7|2", await ProductStockAsync(app, product));
    }

    [Fact]
    public async Task TheSameKeyWithAnotherBodyIsRefused()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var key = Guid.NewGuid().ToString();
        await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 5 }, key);

        await AssertProblemAsync(
            await ReceiveAsync(app, operatorId, new { productId = product, warehouseId = warehouse, quantity = 6 }, key),
            HttpStatusCode.UnprocessableEntity,
            "idempotency-key-reused");
        Assert.Equal(1L, await EntryCountAsync(app));
        Assert.Equal("5|1", await ProductStockAsync(app, product));
    }

    [Fact]
    public async Task TheSameKeyForAnotherProductAtTheSameTimeIsRefused()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var first = await ProductAsync(app, "SKU-1");
        var second = await ProductAsync(app, "SKU-2");
        var warehouse = await WarehouseAsync(app, "Main-1");
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(
            ReceiveAsync(app, operatorId, new { productId = first, warehouseId = warehouse, quantity = 1 }, key),
            ReceiveAsync(app, operatorId, new { productId = second, warehouseId = warehouse, quantity = 1 }, key));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.UnprocessableEntity], responses.Select(r => r.StatusCode).Order());
        Assert.Equal(1L, await EntryCountAsync(app));
    }

    [Fact]
    public async Task TwoIdenticalSubmissionsAtTheSameTimeRecordOneEntry()
    {
        await using var app = await MigratedAsync();
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");
        var key = Guid.NewGuid().ToString();
        var body = new { productId = product, warehouseId = warehouse, quantity = 4 };

        var responses = await Task.WhenAll(ReceiveAsync(app, operatorId, body, key), ReceiveAsync(app, operatorId, body, key));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Created], responses.Select(r => r.StatusCode).Order());
        var answers = await Task.WhenAll(responses.Select(JsonAsync));
        Assert.Single(answers.Select(a => a.GetProperty("entryId").GetGuid()).Distinct());
        Assert.Equal(1L, await EntryCountAsync(app));
        Assert.Equal("4|1", await ProductStockAsync(app, product));
    }

    [Fact]
    public async Task AViewerCannotReceive()
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, InventoryRoles.Viewer);
        var product = await ProductAsync(app);
        var warehouse = await WarehouseAsync(app, "Main-1");

        await AssertProblemAsync(
            await ReceiveAsync(app, viewer, new { productId = product, warehouseId = warehouse, quantity = 1 }, Guid.NewGuid().ToString()),
            HttpStatusCode.Forbidden,
            "permission-denied");
        Assert.Equal(0L, await EntryCountAsync(app));
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
