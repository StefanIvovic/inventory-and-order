using Npgsql;
using Order.Api.Ordering;
using Order.Api.Persistence;

namespace Order.Tests;

public sealed class OrderTableTests(ContainersFixture containers)
{
    [Fact]
    public async Task ANumberIsUniquePerShop()
    {
        await using var app = await MigratedAsync();
        await OrderAsync(app, "acme", 1001);
        await OrderAsync(app, "globex", 1001);

        var error = await Assert.ThrowsAsync<PostgresException>(() => OrderAsync(app, "acme", 1001));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal(OrderDbContext.OrderNumberIndex, error.ConstraintName);
    }

    [Fact]
    public async Task AnIdempotencyKeyIsUniquePerShop()
    {
        await using var app = await MigratedAsync();
        var key = Guid.NewGuid();
        await OrderAsync(app, "acme", 1001, key);
        await OrderAsync(app, "globex", 1001, key);

        var error = await Assert.ThrowsAsync<PostgresException>(() => OrderAsync(app, "acme", 1002, key));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal(OrderDbContext.OrderIdempotencyKeyIndex, error.ConstraintName);
    }

    [Fact]
    public async Task ALineIsKeyedByItsNumberAndBelongsToAnOrder()
    {
        await using var app = await MigratedAsync();
        var order = await OrderAsync(app, "acme", 1001);
        await LineAsync(app, order, 1, 2);

        var repeated = await Assert.ThrowsAsync<PostgresException>(() => LineAsync(app, order, 1, 2));
        var orphan = await Assert.ThrowsAsync<PostgresException>(() => LineAsync(app, Guid.NewGuid(), 1, 2));
        var empty = await Assert.ThrowsAsync<PostgresException>(() => LineAsync(app, order, 2, 0));

        Assert.Equal("PK_order_lines", repeated.ConstraintName);
        Assert.Equal(OrderDbContext.OrderLineOrderForeignKey, orphan.ConstraintName);
        Assert.Equal(OrderDbContext.OrderLineQuantityCheck, empty.ConstraintName);
    }

    [Fact]
    public async Task AStatusMustBeAnOrderStatus()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => OrderAsync(app, "acme", 1001, status: Guid.NewGuid()));

        Assert.Equal(OrderDbContext.OrderStatusForeignKey, error.ConstraintName);
    }

    [Fact]
    public async Task TheListsHaveTheirIndexes()
    {
        await using var app = await MigratedAsync();

        var indexes = await app.ScalarAsync<string>(
            "SELECT string_agg(indexname, ',' ORDER BY indexname) FROM pg_indexes WHERE tablename = 'orders' AND indexname LIKE 'ix_%'");

        Assert.Equal(
            string.Join(",", new[] { OrderDbContext.OrderCustomerIndex, OrderDbContext.OrderEmailIndex, OrderDbContext.OrderPlacedIndex, OrderDbContext.OrderStatusIndex }.Order(StringComparer.Ordinal)),
            indexes);
    }

    [Fact]
    public async Task OrderNumbersStartAt1001AndCountPerShop()
    {
        await using var app = await MigratedAsync();

        var numbers = new List<long>
        {
            await app.ScalarAsync<long>(OrderNumbers.NextSql, ("tenant", "acme")),
            await app.ScalarAsync<long>(OrderNumbers.NextSql, ("tenant", "acme")),
            await app.ScalarAsync<long>(OrderNumbers.NextSql, ("tenant", "globex")),
        };

        Assert.Equal([1001L, 1002L, 1001L], numbers);
    }

    private static async Task<Guid> OrderAsync(OrderApp app, string tenant, long number, Guid? key = null, Guid? status = null)
    {
        var id = Guid.CreateVersion7();
        await app.ExecuteAsync(
            """
            INSERT INTO orders ("TenantId", "Id", "Number", "CustomerId", "CustomerEmail", "NormalizedCustomerEmail", "StatusId", "Currency", "Total", "IdempotencyKey", "PlacedAt")
            VALUES (@tenant, @id, @number, @customer, 'c@acme.test', 'C@ACME.TEST', @status, 'EUR', 10, @key, now())
            """,
            ("tenant", tenant), ("id", id), ("number", number), ("customer", Guid.NewGuid()),
            ("status", status ?? OrderStatuses.WaitingForStockValue.Id), ("key", key ?? Guid.NewGuid()));
        return id;
    }

    private static Task LineAsync(OrderApp app, Guid order, int lineNumber, int quantity) =>
        app.ExecuteAsync(
            """
            INSERT INTO order_lines ("TenantId", "OrderId", "LineNumber", "ProductId", "Sku", "Name", "UnitPrice", "Quantity", "LineTotal")
            VALUES ('acme', @order, @line, @product, 'A-1', 'Lamp', 5, @quantity, 5 * @quantity)
            """,
            ("order", order), ("line", lineNumber), ("product", Guid.NewGuid()), ("quantity", quantity));

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
