using System.Net;
using Identity.Contracts;
using Product.Api.Authorization;
using static Product.Tests.CatalogApi;

namespace Product.Tests;

public sealed class CustomerPermissionTests(ContainersFixture containers)
{
    [Fact]
    public async Task ACustomerUnknownToProductReadsTheCatalogWithoutAnyAssignment()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);

        var response = await SendAsCustomerAsync(app, HttpMethod.Get, Guid.NewGuid(), "/catalog/products");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ARegisteredCustomerReadsTheCatalog()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        var customer = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, customer, "customer");

        Assert.Equal(HttpStatusCode.OK, (await SendAsCustomerAsync(app, HttpMethod.Get, customer, "/catalog/products")).StatusCode);
    }

    [Fact]
    public async Task ADisabledCustomerIsRefused()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        var customer = Guid.NewGuid();
        await app.AddLocalUserAsync(Tenant, customer, "customer", disabled: true);

        var response = await SendAsCustomerAsync(app, HttpMethod.Get, customer, "/catalog/products");

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "permission-denied");
    }

    [Fact]
    public async Task DisablingACustomerTakesEffectOnTheNextRequest()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        var customer = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.OK, (await SendAsCustomerAsync(app, HttpMethod.Get, customer, "/catalog/products")).StatusCode);

        await app.InvokeAsync(Tenant, new UserDisabled(customer, Tenant));

        await Eventually.TrueAsync(
            async () => (await SendAsCustomerAsync(app, HttpMethod.Get, customer, "/catalog/products")).StatusCode == HttpStatusCode.Forbidden,
            "the disabled customer's cached permissions are refreshed");
    }

    [Theory]
    [InlineData("GET", "/products")]
    [InlineData("GET", "/products/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/products")]
    [InlineData("PUT", "/products/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/products/00000000-0000-0000-0000-000000000001/archive")]
    [InlineData("POST", "/products/00000000-0000-0000-0000-000000000001/restore")]
    [InlineData("GET", "/currencies")]
    [InlineData("POST", "/currencies")]
    [InlineData("DELETE", "/currencies/EUR")]
    [InlineData("GET", "/settings")]
    [InlineData("PUT", "/settings/default-currency")]
    [InlineData("GET", "/roles")]
    [InlineData("PUT", "/users/00000000-0000-0000-0000-000000000001/roles/product.viewer")]
    [InlineData("DELETE", "/users/00000000-0000-0000-0000-000000000001/roles/product.viewer")]
    public async Task ACustomerIsRefusedEveryStaffRoute(string method, string path)
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);

        var response = await SendAsCustomerAsync(app, new HttpMethod(method), Guid.NewGuid(), path, method is "POST" or "PUT" ? new { } : null);

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "permission-denied");
    }

    [Theory]
    [InlineData(ProductRoles.Viewer)]
    [InlineData(ProductRoles.Administrator)]
    public async Task StaffWhoMayViewProductsReadTheCatalog(string role)
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        var staff = Guid.NewGuid();
        await app.AssignAsync(Tenant, staff, role);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(app, HttpMethod.Get, staff, "/catalog/products")).StatusCode);
    }

    [Fact]
    public void EveryRoleThatViewsProductsAlsoViewsTheCatalog()
    {
        Assert.All(
            ProductRoles.Tenant.Values.Where(permissions => permissions.Contains(ProductPermissions.ProductsView)),
            permissions => Assert.Contains(ProductPermissions.CatalogView, permissions));
    }

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
