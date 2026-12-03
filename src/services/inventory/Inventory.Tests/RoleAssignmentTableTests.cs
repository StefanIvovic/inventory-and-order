using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory.Tests;

public sealed class RoleAssignmentTableTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OneRowPerTenantUserAndRole()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, "inventory.viewer");

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.AssignAsync("acme", user, "inventory.viewer"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        await app.AssignAsync("globex", user, "inventory.viewer");
        await app.AssignAsync("acme", user, "inventory.operator");
        await app.AssignAsync("acme", user, "inventory.manager");
    }

    [Fact]
    public async Task TheDatabaseRefusesAnUnknownRole()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.AssignAsync("acme", Guid.NewGuid(), "product.viewer"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnAssignments()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, "inventory.viewer");
        await app.AssignAsync("globex", user, "inventory.manager");

        var tenant = new TenantContext();
        tenant.Set("acme");
        await using var db = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseNpgsql(app.Database).Options, tenant);

        var roles = await db.RoleAssignments.Select(a => a.Role).ToListAsync(Cancellation);

        Assert.Equal(["inventory.viewer"], roles);
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
