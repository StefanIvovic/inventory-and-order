using BuildingBlocks.Testing;

namespace Inventory.Tests;

public sealed class NoRolesRouteTests(ContainersFixture containers)
{
    [Fact]
    public async Task EveryRouteDeniesAUserWithoutRoles()
    {
        await using var app = await InventoryApp.StartAsync(containers);
        using var client = app.CreateClient();
        await app.WaitUntilMigratedAsync();

        var report = await NoRolesRouteCheck.RunAsync(app.Services, client, InventoryApp.Audience, TestContext.Current.CancellationToken);
        TestContext.Current.TestOutputHelper?.WriteLine(report.ToString());

        Assert.True(report.Failures.Count == 0, report.ToString());
        Assert.Equal(
            [
                "DELETE /users/{id:guid}/roles/{role} (Tenant)",
                "GET /products (Tenant)",
                "GET /roles (Tenant)",
                "GET /staff (Tenant)",
                "GET /stock (Tenant)",
                "GET /stock/{productId:guid}/{warehouseId:guid}/entries (Tenant)",
                "GET /users/{id:guid}/roles (Tenant)",
                "GET /warehouses (Tenant)",
                "GET /warehouses/{id:guid} (Tenant)",
                "POST /stock/adjustments (Tenant)",
                "POST /stock/receipts (Tenant)",
                "POST /warehouses (Tenant)",
                "POST /warehouses/{id:guid}/deactivate (Tenant)",
                "PUT /users/{id:guid}/roles/{role} (Tenant)",
                "PUT /warehouses/{id:guid} (Tenant)",
            ],
            report.Checked.Order(StringComparer.Ordinal));
        Assert.Equal(["GET /lookups/{typeCode}/values"], report.SignedIn);
        Assert.Contains("GET /health/live", report.Skipped);
        Assert.Contains("GET /health/ready", report.Skipped);
    }
}
