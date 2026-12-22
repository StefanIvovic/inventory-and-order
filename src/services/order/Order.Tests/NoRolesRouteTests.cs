using BuildingBlocks.Testing;

namespace Order.Tests;

public sealed class NoRolesRouteTests(ContainersFixture containers)
{
    [Fact]
    public async Task EveryRouteDeniesAUserWithoutRoles()
    {
        await using var app = await OrderApp.StartAsync(containers);
        using var client = app.CreateClient();
        await app.WaitUntilMigratedAsync();

        var report = await NoRolesRouteCheck.RunAsync(app.Services, client, OrderApp.Audience, TestContext.Current.CancellationToken);
        TestContext.Current.TestOutputHelper?.WriteLine(report.ToString());

        Assert.True(report.Failures.Count == 0, report.ToString());
        Assert.Equal(
            [
                "DELETE /cart/lines/{productId:guid} (Tenant)",
                "DELETE /users/{id:guid}/roles/{role} (Tenant)",
                "GET /cart (Tenant)",
                "GET /my/orders (Tenant)",
                "GET /my/orders/{id:guid} (Tenant)",
                "GET /orders (Tenant)",
                "GET /orders/{id:guid} (Tenant)",
                "GET /roles (Tenant)",
                "GET /staff (Tenant)",
                "GET /users/{id:guid}/roles (Tenant)",
                "POST /cart/lines (Tenant)",
                "POST /orders (Tenant)",
                "POST /orders/{id:guid}/cancel (Tenant)",
                "PUT /cart/lines/{productId:guid} (Tenant)",
                "PUT /users/{id:guid}/roles/{role} (Tenant)",
            ],
            report.Checked.Order(StringComparer.Ordinal));
        Assert.Equal(["GET /lookups/{typeCode}/values"], report.SignedIn);
        Assert.Contains("GET /health/live", report.Skipped);
        Assert.Contains("GET /health/ready", report.Skipped);
    }
}
