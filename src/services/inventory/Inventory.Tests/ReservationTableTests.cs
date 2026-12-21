using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory.Tests;

public sealed class ReservationTableTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ReservedStartsAtZero()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await app.ExecuteAsync(
            "INSERT INTO product_stock (\"TenantId\", \"ProductId\", \"OnHand\", \"Version\") VALUES (@tenant, @product, 5, 0)",
            ("tenant", Tenant), ("product", product));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT \"Reserved\" FROM product_stock WHERE \"ProductId\" = @product", ("product", product)));
    }

    [Theory]
    [InlineData(5, 6)]
    [InlineData(5, -1)]
    [InlineData(0, 1)]
    public async Task ReservedStaysBetweenZeroAndOnHand(long onHand, long reserved)
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertProductStockAsync(app, Guid.NewGuid(), onHand, reserved));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.ProductStockReservedCheck, error.ConstraintName);
    }

    [Fact]
    public async Task OnHandCannotDropBelowReserved()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await InsertProductStockAsync(app, product, 5, 3);

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync(
            "UPDATE product_stock SET \"OnHand\" = 2 WHERE \"ProductId\" = @product", ("product", product)));

        Assert.Equal(InventoryDbContext.ProductStockReservedCheck, error.ConstraintName);
    }

    [Fact]
    public async Task ReservingAndReleasingMoveReservedAndTheVersion()
    {
        await using var app = await MigratedAsync();
        var product = Guid.NewGuid();
        await InsertProductStockAsync(app, product, 5, 0);

        await using (var db = Db(app))
        {
            var stock = await db.ProductStock.SingleAsync(Cancellation);
            stock.Reserve(3);
            Assert.Equal(2L, stock.Available);
            await db.SaveChangesAsync(Cancellation);
        }

        Assert.Equal((5L, 3L, 1L), await StockAsync(app, product));

        await using (var db = Db(app))
        {
            var stock = await db.ProductStock.SingleAsync(Cancellation);
            stock.Release(2);
            await db.SaveChangesAsync(Cancellation);
        }

        Assert.Equal((5L, 1L, 2L), await StockAsync(app, product));
    }

    [Fact]
    public async Task OneReservationPerTenantAndOrder()
    {
        await using var app = await MigratedAsync();
        var order = Guid.NewGuid();
        await InsertReservationAsync(app, order);
        await InsertReservationAsync(app, order, "globex");

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertReservationAsync(app, order));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("PK_reservations", error.ConstraintName);
    }

    [Fact]
    public async Task AReservationNeedsAKnownStatus()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertReservationAsync(app, Guid.NewGuid(), status: Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.ReservationStatusForeignKey, error.ConstraintName);
    }

    [Fact]
    public async Task ALineIsKeyedByOrderAndProductAndBelongsToAReservation()
    {
        await using var app = await MigratedAsync();
        var order = Guid.NewGuid();
        var product = Guid.NewGuid();
        await InsertReservationAsync(app, order);
        await InsertLineAsync(app, order, product, 2);

        var duplicate = await Assert.ThrowsAsync<PostgresException>(() => InsertLineAsync(app, order, product, 1));
        var orphan = await Assert.ThrowsAsync<PostgresException>(() => InsertLineAsync(app, Guid.NewGuid(), product, 1));

        Assert.Equal("PK_reservation_lines", duplicate.ConstraintName);
        Assert.Equal(InventoryDbContext.ReservationLineReservationForeignKey, orphan.ConstraintName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ALineReservesAtLeastOneUnit(long quantity)
    {
        await using var app = await MigratedAsync();
        var order = Guid.NewGuid();
        await InsertReservationAsync(app, order);

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertLineAsync(app, order, Guid.NewGuid(), quantity));

        Assert.Equal(InventoryDbContext.ReservationLineQuantityCheck, error.ConstraintName);
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnReservations()
    {
        await using var app = await MigratedAsync();
        var order = Guid.NewGuid();
        var theirs = Guid.NewGuid();
        await InsertReservationAsync(app, order);
        await InsertLineAsync(app, order, Guid.NewGuid(), 1);
        await InsertReservationAsync(app, theirs, "globex");
        await InsertLineAsync(app, theirs, Guid.NewGuid(), 1, "globex");

        await using var db = Db(app);

        Assert.Equal([order], await db.Reservations.Select(r => r.OrderId).ToListAsync(Cancellation));
        Assert.Equal([order], await db.ReservationLines.Select(l => l.OrderId).ToListAsync(Cancellation));
        Assert.Equal(ReservationStatuses.HeldValue.Id, (await db.Reservations.SingleAsync(Cancellation)).StatusId);
    }

    private static InventoryDbContext Db(InventoryApp app)
    {
        var tenant = new TenantContext();
        tenant.Set(Tenant);
        return new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseNpgsql(app.Database).Options, tenant);
    }

    private static async Task<(long OnHand, long Reserved, long Version)> StockAsync(InventoryApp app, Guid product)
    {
        await using var db = Db(app);
        var stock = await db.ProductStock.AsNoTracking().SingleAsync(s => s.ProductId == product, Cancellation);
        return (stock.OnHand, stock.Reserved, stock.Version);
    }

    private static Task InsertProductStockAsync(InventoryApp app, Guid product, long onHand, long reserved) =>
        app.ExecuteAsync(
            "INSERT INTO product_stock (\"TenantId\", \"ProductId\", \"OnHand\", \"Reserved\", \"Version\") VALUES (@tenant, @product, @onHand, @reserved, 0)",
            ("tenant", Tenant), ("product", product), ("onHand", onHand), ("reserved", reserved));

    private static Task InsertReservationAsync(InventoryApp app, Guid order, string tenant = Tenant, Guid? status = null) =>
        app.ExecuteAsync(
            "INSERT INTO reservations (\"TenantId\", \"OrderId\", \"StatusId\", \"CreatedAt\") VALUES (@tenant, @order, @status, now())",
            ("tenant", tenant), ("order", order), ("status", status ?? ReservationStatuses.HeldValue.Id));

    private static Task InsertLineAsync(InventoryApp app, Guid order, Guid product, long quantity, string tenant = Tenant) =>
        app.ExecuteAsync(
            "INSERT INTO reservation_lines (\"TenantId\", \"OrderId\", \"ProductId\", \"Quantity\") VALUES (@tenant, @order, @product, @quantity)",
            ("tenant", tenant), ("order", order), ("product", product), ("quantity", quantity));

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
