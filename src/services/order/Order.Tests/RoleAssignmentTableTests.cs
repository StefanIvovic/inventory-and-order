using BuildingBlocks.Core.Tenancy;
using Order.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Order.Tests;

public sealed class RoleAssignmentTableTests(ContainersFixture containers)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OneRowPerTenantUserAndRole()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.AssignAsync("acme", user, "order.viewer");

        var error = await Assert.ThrowsAsync<PostgresException>(() => app.AssignAsync("acme", user, "order.viewer"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
        await app.AssignAsync("globex", user, "order.viewer");
        await app.AssignAsync("acme", user, "order.manager");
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
        await app.AssignAsync("acme", user, "order.viewer");
        await app.AssignAsync("globex", user, "order.manager");

        var tenant = new TenantContext();
        tenant.Set("acme");
        await using var db = new OrderDbContext(new DbContextOptionsBuilder<OrderDbContext>().UseNpgsql(app.Database).Options, tenant);

        var roles = await db.RoleAssignments.Select(a => a.Role).ToListAsync(Cancellation);

        Assert.Equal(["order.viewer"], roles);
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
