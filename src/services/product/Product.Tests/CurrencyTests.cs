using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Contracts;
using Product.Api.Authorization;

namespace Product.Tests;

public sealed class CurrencyTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheListShowsTheTenantsCurrenciesTheDefaultAndTheFlags()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CatalogData.InsertProductAsync(app, Tenant, "A", "USD", 1m);

        var body = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/currencies"));

        Assert.True(body.GetProperty("actions").GetProperty("canAdd").GetBoolean());
        Assert.Equal(
            ["EUR|Euro|2|True|False|False", "USD|United States dollar|2|False|False|True"],
            body.GetProperty("items").EnumerateArray().Select(c =>
                $"{c.GetProperty("code").GetString()}|{c.GetProperty("name").GetString()}|{c.GetProperty("minorUnits").GetInt32()}|{c.GetProperty("isDefault").GetBoolean()}|{c.GetProperty("actions").GetProperty("canRemove").GetBoolean()}|{c.GetProperty("actions").GetProperty("canSetDefault").GetBoolean()}"));
    }

    [Fact]
    public async Task AViewerSeesTheListWithoutActions()
    {
        await using var app = await MigratedAsync();
        await AdminAsync(app);
        var viewer = Guid.NewGuid();
        await app.AssignAsync(Tenant, viewer, ProductRoles.Viewer);

        var body = await JsonAsync(await SendAsync(app, HttpMethod.Get, viewer, "/currencies"));

        Assert.False(body.GetProperty("actions").GetProperty("canAdd").GetBoolean());
        Assert.All(body.GetProperty("items").EnumerateArray(), c =>
        {
            Assert.False(c.GetProperty("actions").GetProperty("canRemove").GetBoolean());
            Assert.False(c.GetProperty("actions").GetProperty("canSetDefault").GetBoolean());
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Post, viewer, "/currencies", new { code = "CHF", name = "Swiss franc", minorUnits = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Delete, viewer, "/currencies/USD")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(app, HttpMethod.Put, viewer, "/settings/default-currency", new { currency = "USD" })).StatusCode);
    }

    [Fact]
    public async Task AnAdminAddsACurrencyAndMakesItTheDefault()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        Assert.Equal(HttpStatusCode.Created, (await SendAsync(app, HttpMethod.Post, admin, "/currencies", new { code = "JPY", name = " Japanese yen ", minorUnits = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Put, admin, "/settings/default-currency", new { currency = "JPY" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Put, admin, "/settings/default-currency", new { currency = "JPY" })).StatusCode);

        var settings = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/settings"));
        Assert.Equal("JPY", settings.GetProperty("defaultCurrency").GetString());
        Assert.True(settings.GetProperty("canChange").GetBoolean());
        Assert.Equal("Japanese yen|0", await app.ScalarAsync<string>("SELECT \"Name\" || '|' || \"MinorUnits\" FROM tenant_currencies WHERE \"TenantId\" = 'acme' AND \"Code\" = 'JPY'"));
    }

    [Theory]
    [InlineData("eur", "Euro", 2, "code")]
    [InlineData("EURO", "Euro", 2, "code")]
    [InlineData("CHF", "", 2, "name")]
    [InlineData("CHF", "Swiss franc", 5, "minorUnits")]
    [InlineData("CHF", "Swiss franc", -1, "minorUnits")]
    public async Task AnInvalidCurrencyIsAValidationError(string code, string name, int minorUnits, string field)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        var response = await SendAsync(app, HttpMethod.Post, admin, "/currencies", new { code, name, minorUnits });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await JsonAsync(response);
        Assert.Equal("validation-failed", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
    }

    [Fact]
    public async Task AddingACurrencyTheTenantHasIsAConflictButAnotherTenantMayHaveIt()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        var other = Guid.NewGuid();
        await app.InvokeAsync("globex", new TenantCreated("globex", other));

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Post, admin, "/currencies", new { code = "USD", name = "Dollar", minorUnits = 2 }), HttpStatusCode.Conflict, "currency-exists");
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(app, HttpMethod.Post, other, "/currencies", new { code = "CHF", name = "Swiss franc", minorUnits = 2 }, "globex")).StatusCode);
        var acme = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/currencies"));
        Assert.DoesNotContain("CHF", acme.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("code").GetString()));
    }

    [Fact]
    public async Task RemovingFollowsTheRules()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CatalogData.AddCurrencyAsync(app, Tenant, "CHF", "Swiss franc");
        await CatalogData.InsertProductAsync(app, Tenant, "A", "USD", 1m);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Delete, admin, "/currencies/EUR"), HttpStatusCode.Conflict, "currency-is-default");
        await AssertProblemAsync(await SendAsync(app, HttpMethod.Delete, admin, "/currencies/USD"), HttpStatusCode.Conflict, "currency-in-use");
        await AssertProblemAsync(await SendAsync(app, HttpMethod.Delete, admin, "/currencies/GBP"), HttpStatusCode.NotFound, null);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(app, HttpMethod.Delete, admin, "/currencies/CHF")).StatusCode);
        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM tenant_currencies WHERE \"Code\" = 'CHF'"));
    }

    [Fact]
    public async Task TheDefaultMustBeInTheTenantsList()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        var response = await SendAsync(app, HttpMethod.Put, admin, "/settings/default-currency", new { currency = "GBP" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await JsonAsync(response)).GetProperty("errors").TryGetProperty("currency", out _));
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string? code)
    {
        Assert.Equal(status, response.StatusCode);
        if (code is not null)
        {
            Assert.Equal(code, (await JsonAsync(response)).GetProperty("code").GetString());
        }
    }

    private static async Task<Guid> AdminAsync(ProductApp app)
    {
        var admin = Guid.NewGuid();
        await app.InvokeAsync(Tenant, new TenantCreated(Tenant, admin));
        return admin;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

    private static async Task<HttpResponseMessage> SendAsync(ProductApp app, HttpMethod method, Guid caller, string path, object? body = null, string tenant = Tenant)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ProductApp.StaffToken(caller, tenant));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Cancellation);
    }

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
