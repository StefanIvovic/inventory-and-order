using BuildingBlocks.Core.Identity;
using BuildingBlocks.Core.Permissions;
using BuildingBlocks.Core.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Order.Api.Authorization;

namespace Order.Tests;

public sealed class CustomerPermissionTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EveryCustomerHoldsTheFixedCustomerPermissionsWithoutAnyAssignment()
    {
        await using var app = await MigratedAsync();

        var granted = await PermissionsOfAsync(app, new User(Guid.NewGuid(), Tenant, UserType.Customer));

        Assert.Equal(
            ["order.cart.manage", "order.my-orders.view", "order.orders.place"],
            granted.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ARegisteredCustomerHoldsTheCustomerPermissions()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, customer, "customer");

        var granted = await PermissionsOfAsync(app, new User(customer, Tenant, UserType.Customer));

        Assert.Equal(OrderPermissions.Customer.Order(StringComparer.Ordinal), granted.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ADisabledCustomerHoldsNothing()
    {
        await using var app = await MigratedAsync();
        var customer = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, customer, "customer", disabled: true);

        Assert.Empty(await PermissionsOfAsync(app, new User(customer, Tenant, UserType.Customer)));
    }

    [Fact]
    public async Task AManagerHoldsNoCustomerPermission()
    {
        await using var app = await MigratedAsync();
        var manager = Guid.NewGuid();
        await app.AssignAsync(Tenant, manager, OrderRoles.Manager);

        var granted = await PermissionsOfAsync(app, new User(manager, Tenant, UserType.Staff));

        Assert.Equal(OrderPermissions.Staff.Order(StringComparer.Ordinal), granted.Order(StringComparer.Ordinal));
        Assert.Empty(granted.Intersect(OrderPermissions.Customer));
    }

    [Fact]
    public async Task ThePlatformAdminHoldsNothing()
    {
        await using var app = await MigratedAsync();

        Assert.Empty(await PermissionsOfAsync(app, new User(Guid.NewGuid(), null, UserType.Platform)));
    }

    private static async Task<IReadOnlySet<string>> PermissionsOfAsync(OrderApp app, User user)
    {
        await using var scope = app.Services.CreateAsyncScope();
        if (user.TenantId is { } tenantId)
        {
            scope.ServiceProvider.GetRequiredService<TenantContext>().Set(tenantId);
        }

        var provider = scope.ServiceProvider.GetRequiredService<IPermissionProvider>();
        return await provider.GetPermissionsAsync(user, Cancellation);
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }

    private sealed record User(Guid UserId, string? TenantId, UserType UserType) : ICurrentUser
    {
        public bool IsAuthenticated => true;
    }
}
