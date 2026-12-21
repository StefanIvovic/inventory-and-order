using Inventory.Contracts;
using static Order.Tests.GetCartTests;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class ReservationReplyTests(ContainersFixture containers)
{
    [Fact]
    public async Task StockReservedConfirmsTheOrder()
    {
        await using var app = await MigratedAsync();
        var (order, _, _) = await PlacedAsync(app);

        await app.InvokeAsync(Tenant, new StockReserved(Tenant, order));

        Assert.Equal("confirmed|t|f||", await StateAsync(app, order));
    }

    [Fact]
    public async Task ARejectionRejectsTheOrderAndKeepsHowShortEachLineWas()
    {
        await using var app = await MigratedAsync();
        var (order, lamp, desk) = await PlacedAsync(app);

        await app.InvokeAsync(Tenant, new StockReservationRejected(Tenant, order, [new ReservationShortage(desk, 2, 1)]));

        Assert.Equal("rejected|f|t||1", await StateAsync(app, order));
        Assert.NotEqual(lamp, desk);
    }

    [Fact]
    public async Task AReplyForAnOrderNoLongerWaitingIsIgnored()
    {
        await using var app = await MigratedAsync();
        var (confirmed, _, desk) = await PlacedAsync(app);
        await app.InvokeAsync(Tenant, new StockReserved(Tenant, confirmed));
        var (rejected, _, _) = await PlacedAsync(app);
        await app.InvokeAsync(Tenant, new StockReservationRejected(Tenant, rejected, []));

        await app.InvokeAsync(Tenant, new StockReservationRejected(Tenant, confirmed, [new ReservationShortage(desk, 2, 0)]));
        await app.InvokeAsync(Tenant, new StockReserved(Tenant, rejected));

        Assert.Equal("confirmed|t|f||", await StateAsync(app, confirmed));
        Assert.Equal("rejected|f|t||", await StateAsync(app, rejected));
    }

    [Fact]
    public async Task ARedeliveredReplyChangesNothing()
    {
        await using var app = await MigratedAsync();
        var (order, _, _) = await PlacedAsync(app);
        await app.InvokeAsync(Tenant, new StockReserved(Tenant, order));
        var confirmedAt = await app.ScalarAsync<string>("SELECT \"ConfirmedAt\"::text FROM orders WHERE \"Id\" = @id", ("id", order));

        await app.InvokeAsync(Tenant, new StockReserved(Tenant, order));

        Assert.Equal(confirmedAt, await app.ScalarAsync<string>("SELECT \"ConfirmedAt\"::text FROM orders WHERE \"Id\" = @id", ("id", order)));
    }

    [Fact]
    public async Task AReplyForAnUnknownOrderIsAcknowledged()
    {
        await using var app = await MigratedAsync();

        await app.InvokeAsync(Tenant, new StockReserved(Tenant, Guid.NewGuid()));
        await app.InvokeAsync(Tenant, new StockReservationRejected(Tenant, Guid.NewGuid(), []));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM orders"));
    }

    [Fact]
    public async Task AReplyNamingAnotherTenantThanTheEnvelopeIsRefused()
    {
        await using var app = await MigratedAsync();
        var (order, _, _) = await PlacedAsync(app);

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, new StockReserved("globex", order)));
        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, new StockReservationRejected("globex", order, [])));

        Assert.Equal("waiting-for-stock|f|f||", await StateAsync(app, order));
    }

    internal static async Task<(Guid Order, Guid Lamp, Guid Desk)> PlacedAsync(OrderApp app)
    {
        var customer = Guid.NewGuid();
        var lamp = await ProductAsync(app, "Lamp", 10m, available: 10);
        var desk = await ProductAsync(app, "Desk", 10m, available: 10);
        await CartLinesAsync(app, customer, "EUR", (lamp, 1), (desk, 2));
        var placed = await JsonAsync(await PlaceOrderTests.PlaceAsync(app, customer, Guid.NewGuid()));
        return (placed.GetProperty("id").GetGuid(), lamp, desk);
    }

    private static async Task<string?> StateAsync(OrderApp app, Guid order) =>
        await app.ScalarAsync<string>(
            """
            SELECT v."Code" || '|' || (o."ConfirmedAt" IS NOT NULL)::text::char || '|' || (o."RejectedAt" IS NOT NULL)::text::char || '|'
                || coalesce((SELECT string_agg(coalesce(l."ShortBy"::text, ''), '|' ORDER BY l."LineNumber") FROM order_lines l WHERE l."OrderId" = o."Id"), '')
            FROM orders o JOIN lookup_values v ON v."Id" = o."StatusId"
            WHERE o."Id" = @id
            """,
            ("id", order));

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
