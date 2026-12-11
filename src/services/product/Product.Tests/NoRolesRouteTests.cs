using BuildingBlocks.Testing;

namespace Product.Tests;

public sealed class NoRolesRouteTests(ContainersFixture containers)
{
    [Fact]
    public async Task EveryRouteDeniesAUserWithoutRoles()
    {
        await using var app = await ProductApp.StartAsync(containers);
        using var client = app.CreateClient();
        await app.WaitUntilMigratedAsync();

        var report = await NoRolesRouteCheck.RunAsync(app.Services, client, ProductApp.Audience, TestContext.Current.CancellationToken);
        TestContext.Current.TestOutputHelper?.WriteLine(report.ToString());

        Assert.True(report.Failures.Count == 0, report.ToString());
        Assert.Equal(
            [
                "DELETE /currencies/{code} (Tenant)",
                "DELETE /users/{id:guid}/roles/{role} (Tenant)",
                "GET /catalog/products (Tenant)",
                "GET /catalog/products/{id:guid} (Tenant)",
                "GET /currencies (Tenant)",
                "GET /products (Tenant)",
                "GET /products/{id:guid} (Tenant)",
                "GET /roles (Tenant)",
                "GET /settings (Tenant)",
                "GET /staff (Tenant)",
                "GET /users/{id:guid}/roles (Tenant)",
                "POST /currencies (Tenant)",
                "POST /products (Tenant)",
                "POST /products/{id:guid}/archive (Tenant)",
                "POST /products/{id:guid}/restore (Tenant)",
                "PUT /products/{id:guid} (Tenant)",
                "PUT /settings/default-currency (Tenant)",
                "PUT /users/{id:guid}/roles/{role} (Tenant)",
            ],
            report.Checked.Order(StringComparer.Ordinal));
        Assert.Equal(["GET /lookups/{typeCode}/values"], report.SignedIn);
        Assert.Contains("GET /health/live", report.Skipped);
        Assert.Contains("GET /health/ready", report.Skipped);
    }
}
