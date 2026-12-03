using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory.Tests;

public sealed class LocalUserTableTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OneRowPerTenantAndUser()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync("acme", user);
        await app.AddLocalUserAsync("acme", user, "customer");
        await app.AddLocalUserAsync("globex", user, "customer");

        Assert.Equal("staff", (await app.FindLocalUserAsync("acme", user))!.UserType);
        Assert.Equal("customer", (await app.FindLocalUserAsync("globex", user))!.UserType);
    }

    [Fact]
    public async Task TheDatabaseRefusesAnUnknownUserType()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.AddLocalUserAsync("acme", Guid.NewGuid(), "platform"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [Fact]
    public async Task AnAssignmentNeedsAKnownLocalUser()
    {
        await using var app = await MigratedAsync();

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.AssignWithoutLocalUserAsync("acme", Guid.NewGuid(), "inventory.viewer"));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnLocalUsers()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AddLocalUserAsync("acme", user);
        await app.AddLocalUserAsync("globex", Guid.NewGuid());

        var tenant = new TenantContext();
        tenant.Set("acme");
        await using var db = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseNpgsql(app.Database).Options, tenant);

        Assert.Equal([user], await db.LocalUsers.Select(u => u.UserId).ToListAsync(Cancellation));
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
