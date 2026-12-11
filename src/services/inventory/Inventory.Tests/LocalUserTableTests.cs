using BuildingBlocks.Core.Tenancy;
using Identity.Contracts;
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

    [Fact]
    public async Task RegisteringStoresTheNormalizedEmailAndAnotherRegistrationUpdatesIt()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();

        await app.InvokeAsync("acme", new UserRegistered(user, "acme", "staff", "Ann@Acme.test"));
        var first = await NormalizedEmailOfAsync(app, "acme", user);
        await app.InvokeAsync("acme", new UserRegistered(user, "acme", "staff", "ann.b@acme.test"));

        Assert.Equal("ANN@ACME.TEST", first);
        Assert.Equal("ANN.B@ACME.TEST", await NormalizedEmailOfAsync(app, "acme", user));
    }

    [Fact]
    public async Task AUserKnownOnlyFromTenantCreatedOrUserDisabledHasNoNormalizedEmail()
    {
        await using var app = await MigratedAsync();
        var admin = Guid.NewGuid();
        var disabled = Guid.NewGuid();

        await app.InvokeAsync("acme", new TenantCreated("acme", admin));
        await app.InvokeAsync("acme", new UserDisabled(disabled, "acme"));

        Assert.Null(await NormalizedEmailOfAsync(app, "acme", admin));
        Assert.Null(await NormalizedEmailOfAsync(app, "acme", disabled));
    }

    [Fact]
    public void NormalizeTrimsAndUpperCases()
    {
        Assert.Equal("ANN@ACME.TEST", LocalUser.Normalize(" Ann@Acme.test "));
    }

    [Fact]
    public async Task TheNormalizedEmailUsesByteOrder()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(
            "C",
            await app.ScalarAsync<string>("SELECT collation_name FROM information_schema.columns WHERE table_name = 'local_users' AND column_name = 'NormalizedEmail'"));
    }

    [Theory]
    [InlineData(
        "ix_local_users_staff_list",
        "CREATE INDEX ix_local_users_staff_list ON public.local_users USING btree (\"TenantId\", \"NormalizedEmail\", \"UserId\") INCLUDE (\"Email\") WHERE (((\"UserType\")::text = 'staff'::text) AND (NOT \"IsDisabled\"))")]
    [InlineData(
        "ix_role_assignments_role_users",
        "CREATE INDEX ix_role_assignments_role_users ON public.role_assignments USING btree (\"TenantId\", \"Role\", \"UserId\")")]
    public async Task TheStaffListIsIndexed(string name, string definition)
    {
        await using var app = await MigratedAsync();

        Assert.Equal(definition, await app.ScalarAsync<string>("SELECT indexdef FROM pg_indexes WHERE indexname = @name", ("name", name)));
    }

    private static Task<string?> NormalizedEmailOfAsync(InventoryApp app, string tenant, Guid user) =>
        app.ScalarAsync<string>(
            "SELECT \"NormalizedEmail\" FROM local_users WHERE \"TenantId\" = @tenant AND \"UserId\" = @user",
            ("tenant", tenant), ("user", user));

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
