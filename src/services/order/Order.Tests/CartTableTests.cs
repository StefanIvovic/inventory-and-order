using Npgsql;
using Order.Api.Persistence;

namespace Order.Tests;

public sealed class CartTableTests(ContainersFixture containers)
{
    [Fact]
    public async Task OneCartPerCustomerPerShop()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        await CartAsync(app, "acme", customer);
        await CartAsync(app, "globex", customer);

        var error = await Assert.ThrowsAsync<PostgresException>(() => CartAsync(app, "acme", customer));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("PK_carts", error.ConstraintName);
    }

    [Fact]
    public async Task OneLinePerProduct()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        var product = Guid.NewGuid();
        await CartAsync(app, "acme", customer);
        await LineAsync(app, customer, product, 1);

        var error = await Assert.ThrowsAsync<PostgresException>(() => LineAsync(app, customer, product, 2));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal("PK_cart_lines", error.ConstraintName);
    }

    [Fact]
    public async Task ALineBelongsToACart()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => LineAsync(app, Guid.NewGuid(), Guid.NewGuid(), 1));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal(OrderDbContext.CartLineCartForeignKey, error.ConstraintName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public async Task AQuantityIsFrom1To999(int quantity)
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        await CartAsync(app, "acme", customer);
        await LineAsync(app, customer, Guid.NewGuid(), 1);
        await LineAsync(app, customer, Guid.NewGuid(), 999);

        var error = await Assert.ThrowsAsync<PostgresException>(() => LineAsync(app, customer, Guid.NewGuid(), quantity));

        Assert.Equal(OrderDbContext.CartLineQuantityCheck, error.ConstraintName);
    }

    [Fact]
    public async Task ACartCurrencyIsThreeCapitalLetters()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync(
            "INSERT INTO carts (\"TenantId\", \"CustomerId\", \"Currency\", \"UpdatedAt\") VALUES ('acme', @customer, 'eur', now())",
            ("customer", Guid.NewGuid())));

        Assert.Equal(OrderDbContext.CartCurrencyCheck, error.ConstraintName);
    }

    [Fact]
    public async Task RemovingACartRemovesItsLines()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        await CartAsync(app, "acme", customer);
        await LineAsync(app, customer, Guid.NewGuid(), 2);

        await app.ExecuteAsync("DELETE FROM carts WHERE \"CustomerId\" = @customer", ("customer", customer));

        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM cart_lines"));
    }

    private static Task CartAsync(OrderApp app, string tenant, Guid customer) =>
        app.ExecuteAsync(
            "INSERT INTO carts (\"TenantId\", \"CustomerId\", \"UpdatedAt\") VALUES (@tenant, @customer, now())",
            ("tenant", tenant), ("customer", customer));

    private static Task LineAsync(OrderApp app, Guid customer, Guid product, int quantity) =>
        app.ExecuteAsync(
            "INSERT INTO cart_lines (\"TenantId\", \"CustomerId\", \"ProductId\", \"Quantity\", \"AddedAt\") VALUES ('acme', @customer, @product, @quantity, now())",
            ("customer", customer), ("product", product), ("quantity", quantity));

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
