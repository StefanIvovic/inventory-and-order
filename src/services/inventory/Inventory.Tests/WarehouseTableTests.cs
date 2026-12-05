using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory.Tests;

public sealed class WarehouseTableTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OneCodePerTenantIgnoringCase()
    {
        await using var app = await MigratedAsync();
        await InsertAsync(app, "acme", "Main-1");

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(app, "acme", "MAIN-1"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.WarehouseCodeIndex, error.ConstraintName);
    }

    [Fact]
    public async Task TheSameCodeIsAllowedInAnotherTenant()
    {
        await using var app = await MigratedAsync();
        await InsertAsync(app, "acme", "MAIN-1");

        await InsertAsync(app, "globex", "MAIN-1");
    }

    [Fact]
    public async Task TheStatusMustBeALookupValue()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => InsertAsync(app, "acme", "MAIN-1", Guid.NewGuid()));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
        Assert.Equal(InventoryDbContext.WarehouseStatusForeignKey, error.ConstraintName);
    }

    [Fact]
    public async Task AWarehouseStatusInUseCannotBeDeleted()
    {
        await using var app = await MigratedAsync();
        await InsertAsync(app, "acme", "MAIN-1");

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.ExecuteAsync(
            "DELETE FROM lookup_values WHERE \"Id\" = @id", ("id", WarehouseStatuses.ActiveValue.Id)));

        Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnWarehouses()
    {
        await using var app = await MigratedAsync();
        await InsertAsync(app, "acme", "A");
        await InsertAsync(app, "globex", "B");

        var tenant = new TenantContext();
        tenant.Set("acme");
        await using var db = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseNpgsql(app.Database).Options, tenant);

        Assert.Equal(["A"], await db.Warehouses.Select(w => w.Code).ToListAsync(Cancellation));
    }

    private static Task InsertAsync(InventoryApp app, string tenant, string code, Guid? statusId = null) =>
        app.ExecuteAsync(
            "INSERT INTO warehouses (\"Id\", \"TenantId\", \"Code\", \"NormalizedCode\", \"Name\", \"NormalizedName\", \"Address\", \"StatusId\", \"CreatedAt\", \"UpdatedAt\") VALUES (gen_random_uuid(), @tenant, @code, upper(@code), @code, upper(@code), 'Somewhere 1', @status, now(), now())",
            ("tenant", tenant), ("code", code), ("status", statusId ?? WarehouseStatuses.ActiveValue.Id));

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
