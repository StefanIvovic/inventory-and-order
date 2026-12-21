using BuildingBlocks.Testing;
using Inventory.Contracts;
using static Inventory.Tests.ReservationApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class ReleaseReservationTests(ContainersFixture containers) : IAsyncLifetime
{
    private readonly RabbitMqFixture broker = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await broker.InitializeAsync();

    public async ValueTask DisposeAsync() => await broker.DisposeAsync();

    [Fact]
    public async Task ReleasingAHeldReservationFreesItsUnitsAndAnnouncesThem()
    {
        await using var app = await MigratedAsync();
        var (lamp, desk) = await StockedAsync(app, 5, 2);
        var order = Guid.NewGuid();
        await app.InvokeAsync(Tenant, new ReserveStock(Tenant, order, [new ReservationLine(lamp, 3), new ReservationLine(desk, 2)]));
        await using var capture = await CaptureAsync();

        await app.InvokeAsync(Tenant, new ReleaseReservation(Tenant, order));

        var events = await capture.TakeAsync(2);
        Assert.All(events, e => Assert.Equal(Availability, e.Key));
        Assert.Equal(
            ["DESK|2|0|2|3", "LAMP|5|0|5|3"],
            events.Select(e => $"{e.Body.GetProperty("sku")}|{e.Body.GetProperty("onHand")}|{e.Body.GetProperty("reserved")}|{e.Body.GetProperty("available")}|{e.Body.GetProperty("version")}").Order(StringComparer.Ordinal));
        Assert.Equal("5|0|3", await StockOfAsync(app, lamp));
        Assert.Equal("released", await StatusOfAsync(app, order));
        Assert.NotNull(await app.ScalarAsync<DateTime?>("SELECT \"ReleasedAt\" FROM reservations WHERE \"OrderId\" = @order", ("order", order)));
    }

    [Fact]
    public async Task ARepeatedReleaseChangesNothing()
    {
        await using var app = await MigratedAsync();
        var (lamp, _) = await StockedAsync(app, 5, 1);
        var order = Guid.NewGuid();
        await app.InvokeAsync(Tenant, new ReserveStock(Tenant, order, [new ReservationLine(lamp, 3)]));
        await app.InvokeAsync(Tenant, new ReleaseReservation(Tenant, order));
        await using var capture = await CaptureAsync();

        await app.InvokeAsync(Tenant, new ReleaseReservation(Tenant, order));

        await Task.Delay(TimeSpan.FromSeconds(2), Cancellation);
        Assert.Empty(await capture.TakeAvailableAsync());
        Assert.Equal("5|0|3", await StockOfAsync(app, lamp));
    }

    [Fact]
    public async Task AReleaseBeforeTheReserveIsKeptSoTheLateReserveIsRejected()
    {
        await using var app = await MigratedAsync();
        var (lamp, _) = await StockedAsync(app, 5, 1);
        var order = Guid.NewGuid();
        await using var capture = await CaptureAsync();

        await app.InvokeAsync(Tenant, new ReleaseReservation(Tenant, order));
        await app.InvokeAsync(Tenant, new ReserveStock(Tenant, order, [new ReservationLine(lamp, 3)]));

        var rejected = Assert.Single(await capture.TakeAsync(1));
        Assert.Equal(Rejected, rejected.Key);
        Assert.Empty(rejected.Body.GetProperty("shortages").EnumerateArray());
        Assert.Equal("released", await StatusOfAsync(app, order));
        Assert.Equal("5|0|1", await StockOfAsync(app, lamp));
    }

    [Fact]
    public async Task AReleaseForAnotherTenantThanTheEnvelopeIsRefused()
    {
        await using var app = await MigratedAsync();
        var (lamp, _) = await StockedAsync(app, 5, 1);
        var order = Guid.NewGuid();
        await app.InvokeAsync(Tenant, new ReserveStock(Tenant, order, [new ReservationLine(lamp, 3)]));

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, new ReleaseReservation("globex", order)));

        Assert.Equal("held", await StatusOfAsync(app, order));
        Assert.Equal("5|3|2", await StockOfAsync(app, lamp));
    }

    private Task<EventCapture> CaptureAsync() => EventCapture.StartAsync(broker.ConnectionString, Reserved, Rejected, Availability);

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers, rabbitMq: broker.ConnectionString);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
