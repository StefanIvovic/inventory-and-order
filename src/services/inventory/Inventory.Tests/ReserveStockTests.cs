using System.Text.Json;
using BuildingBlocks.Testing;
using Inventory.Api.Authorization;
using Inventory.Api.Stock;
using Inventory.Contracts;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class ReserveStockTests(ContainersFixture containers) : IAsyncLifetime
{
    private const string Reserved = "inventory.stock-reserved.v1";
    private const string Rejected = "inventory.stock-reservation-rejected.v1";
    private const string Availability = "inventory.product-availability-changed.v1";

    private readonly RabbitMqFixture broker = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await broker.InitializeAsync();

    public async ValueTask DisposeAsync() => await broker.DisposeAsync();

    [Fact]
    public async Task WhenEveryLineIsCoveredTheStockIsHeldAndAnnounced()
    {
        await using var app = await MigratedAsync();
        var (lamp, desk) = await StockedAsync(app, 5, 2);
        var order = Guid.NewGuid();
        await using var capture = await CaptureAsync();

        await app.InvokeAsync(Tenant, new ReserveStock(Tenant, order, [new ReservationLine(lamp, 3), new ReservationLine(desk, 2)]));

        var events = await capture.TakeAsync(3);
        Assert.Equal([$"{Reserved}|acme|{order}"], events.Where(e => e.Key == Reserved).Select(e => $"{e.Key}|{e.TenantId}|{e.Body.GetProperty("orderId")}"));
        Assert.Equal(
            ["DESK|2|2|0|2", "LAMP|5|3|2|2"],
            events.Where(e => e.Key == Availability).Select(AvailabilityOf).Order(StringComparer.Ordinal));
        Assert.Equal("5|3|2", await StockOfAsync(app, lamp));
        Assert.Equal("2|2|2", await StockOfAsync(app, desk));
        Assert.Equal("held", await StatusOfAsync(app, order));
        Assert.Equal(5L, await app.ScalarAsync<long>("SELECT sum(\"Quantity\")::bigint FROM reservation_lines WHERE \"OrderId\" = @order", ("order", order)));
    }

    [Fact]
    public async Task WhenOneLineIsShortNothingIsHeldAndTheShortagesAreNamed()
    {
        await using var app = await MigratedAsync();
        var (lamp, desk) = await StockedAsync(app, 5, 1);
        var unknown = Guid.NewGuid();
        var order = Guid.NewGuid();
        await using var capture = await CaptureAsync();

        await app.InvokeAsync(Tenant, new ReserveStock(Tenant, order, [new ReservationLine(lamp, 3), new ReservationLine(desk, 2), new ReservationLine(unknown, 1)]));

        var rejected = Assert.Single(await capture.TakeAsync(1));
        Assert.Equal(Rejected, rejected.Key);
        Assert.Equal(order, rejected.Body.GetProperty("orderId").GetGuid());
        Assert.Equal(
            new List<string> { $"{desk}|2|1", $"{unknown}|1|0" }.Order(StringComparer.Ordinal),
            rejected.Body.GetProperty("shortages").EnumerateArray().Select(s => $"{s.GetProperty("productId")}|{s.GetProperty("requested")}|{s.GetProperty("available")}").Order(StringComparer.Ordinal));
        await Task.Delay(TimeSpan.FromSeconds(2), Cancellation);
        Assert.Empty(await capture.TakeAvailableAsync());
        Assert.Equal("5|0|1", await StockOfAsync(app, lamp));
        Assert.Equal("1|0|1", await StockOfAsync(app, desk));
        Assert.Null(await StatusOfAsync(app, order));
    }

    [Fact]
    public async Task OnlyOneOfTwoOrdersForTheLastUnitGetsIt()
    {
        await using var app = await MigratedAsync();
        var (lamp, _) = await StockedAsync(app, 1, 1);
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await using var capture = await CaptureAsync(Reserved, Rejected);

        await Task.WhenAll(
            app.InvokeAsync(Tenant, new ReserveStock(Tenant, first, [new ReservationLine(lamp, 1)])),
            app.InvokeAsync(Tenant, new ReserveStock(Tenant, second, [new ReservationLine(lamp, 1)])));

        var events = await capture.TakeAsync(2);
        Assert.Equal([Rejected, Reserved], events.Select(e => e.Key).Order(StringComparer.Ordinal));
        Assert.Equal("1|1|2", await StockOfAsync(app, lamp));
        Assert.Equal(1L, await app.ScalarAsync<long>("SELECT count(*) FROM reservations"));
    }

    [Fact]
    public async Task OrdersTakingTheSameProductsInOppositeOrderDoNotDeadlock()
    {
        await using var app = await MigratedAsync();
        var (lamp, desk) = await StockedAsync(app, 50, 50);

        for (var round = 0; round < 10; round++)
        {
            await Task.WhenAll(
                app.InvokeAsync(Tenant, new ReserveStock(Tenant, Guid.NewGuid(), [new ReservationLine(lamp, 1), new ReservationLine(desk, 1)])),
                app.InvokeAsync(Tenant, new ReserveStock(Tenant, Guid.NewGuid(), [new ReservationLine(desk, 1), new ReservationLine(lamp, 1)])));
        }

        Assert.Equal("50|20|21", await StockOfAsync(app, lamp));
        Assert.Equal("50|20|21", await StockOfAsync(app, desk));
    }

    [Fact]
    public async Task ARedeliveredReserveAnswersAgainAndHoldsOnce()
    {
        await using var app = await MigratedAsync();
        var (lamp, _) = await StockedAsync(app, 5, 1);
        var order = Guid.NewGuid();
        var reserve = new ReserveStock(Tenant, order, [new ReservationLine(lamp, 3)]);
        await app.InvokeAsync(Tenant, reserve);
        await using var capture = await CaptureAsync();

        await app.InvokeAsync(Tenant, reserve);

        Assert.Equal(Reserved, Assert.Single(await capture.TakeAsync(1)).Key);
        await Task.Delay(TimeSpan.FromSeconds(2), Cancellation);
        Assert.Empty(await capture.TakeAvailableAsync());
        Assert.Equal("5|3|2", await StockOfAsync(app, lamp));
    }

    [Fact]
    public async Task AReserveAfterTheOrdersReleaseIsRejectedWithoutShortages()
    {
        await using var app = await MigratedAsync();
        var (lamp, _) = await StockedAsync(app, 5, 1);
        var order = Guid.NewGuid();
        await app.ExecuteAsync(
            "INSERT INTO reservations (\"TenantId\", \"OrderId\", \"StatusId\", \"CreatedAt\", \"ReleasedAt\") VALUES (@tenant, @order, @status, now(), now())",
            ("tenant", Tenant), ("order", order), ("status", ReservationStatuses.ReleasedValue.Id));
        await using var capture = await CaptureAsync();

        await app.InvokeAsync(Tenant, new ReserveStock(Tenant, order, [new ReservationLine(lamp, 3)]));

        var rejected = Assert.Single(await capture.TakeAsync(1));
        Assert.Equal(Rejected, rejected.Key);
        Assert.Empty(rejected.Body.GetProperty("shortages").EnumerateArray());
        Assert.Equal("5|0|1", await StockOfAsync(app, lamp));
    }

    [Fact]
    public async Task AReserveForAnotherTenantThanTheEnvelopeIsRefused()
    {
        await using var app = await MigratedAsync();
        var (lamp, _) = await StockedAsync(app, 5, 1);

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, new ReserveStock("globex", Guid.NewGuid(), [new ReservationLine(lamp, 1)])));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM reservations"));
        Assert.Equal("5|0|1", await StockOfAsync(app, lamp));
    }

    private static string AvailabilityOf(CapturedEvent e) =>
        $"{e.Body.GetProperty("sku")}|{e.Body.GetProperty("onHand")}|{e.Body.GetProperty("reserved")}|{e.Body.GetProperty("available")}|{e.Body.GetProperty("version")}";

    private static async Task<(Guid Lamp, Guid Desk)> StockedAsync(InventoryApp app, long lamps, long desks)
    {
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var lamp = await ProductAsync(app, "LAMP");
        var desk = await ProductAsync(app, "DESK");
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, lamp, warehouse, lamps);
        await ReceivedAsync(app, operatorId, desk, warehouse, desks);
        return (lamp, desk);
    }

    private static Task<string?> StockOfAsync(InventoryApp app, Guid product) =>
        app.ScalarAsync<string>(
            "SELECT \"OnHand\" || '|' || \"Reserved\" || '|' || \"Version\" FROM product_stock WHERE \"ProductId\" = @product",
            ("product", product));

    private static Task<string?> StatusOfAsync(InventoryApp app, Guid order) =>
        app.ScalarAsync<string>(
            "SELECT v.\"Code\" FROM reservations r JOIN lookup_values v ON v.\"Id\" = r.\"StatusId\" WHERE r.\"OrderId\" = @order",
            ("order", order));

    private Task<EventCapture> CaptureAsync() => CaptureAsync(Reserved, Rejected, Availability);

    private Task<EventCapture> CaptureAsync(params string[] keys) => EventCapture.StartAsync(broker.ConnectionString, keys);

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers, rabbitMq: broker.ConnectionString);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
