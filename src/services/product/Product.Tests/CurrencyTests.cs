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

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public async Task PagesFollowEachOtherByCodeWithTheSameTotal(int size)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CatalogData.AddCurrencyAsync(app, Tenant, "JPY", "Japanese yen");
        await CatalogData.AddCurrencyAsync(app, Tenant, "CHF", "Swiss franc");
        await CatalogData.AddCurrencyAsync(app, Tenant, "GBP", "Pound sterling");

        var codes = new List<string?>();
        string? after = null;
        var pages = 0;
        do
        {
            var body = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, $"/currencies?size={size}&includeTotal=true" + (after is null ? string.Empty : $"&after={after}")));
            Assert.Equal(5, body.GetProperty("total").GetInt32());
            Assert.Equal("EUR", body.GetProperty("defaultCurrency").GetProperty("code").GetString());
            Assert.Equal("Euro", body.GetProperty("defaultCurrency").GetProperty("name").GetString());
            codes.AddRange(body.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("code").GetString()));
            after = body.GetProperty("nextCursor").GetString();
            pages++;
        }
        while (after is not null && pages < 10);

        Assert.Equal(["CHF", "EUR", "GBP", "JPY", "USD"], codes);
        Assert.Equal((int)Math.Ceiling(5.0 / size), pages);
    }

    [Fact]
    public async Task TheDefaultPageHas25CurrenciesAndTheTotalIsLeftOutUnlessAsked()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        for (var i = 0; i < 26; i++)
        {
            await CatalogData.AddCurrencyAsync(app, Tenant, $"Q{(char)('A' + (i / 26))}{(char)('A' + (i % 26))}");
        }

        var body = await JsonAsync(await SendAsync(app, HttpMethod.Get, admin, "/currencies"));

        Assert.Equal(25, body.GetProperty("items").GetArrayLength());
        Assert.NotNull(body.GetProperty("nextCursor").GetString());
        Assert.False(body.TryGetProperty("total", out _));
    }

    [Theory]
    [InlineData("eu", new[] { "EUR" })]
    [InlineData(" SW ", new[] { "CHF" })]
    [InlineData("pound", new[] { "GBP" })]
    [InlineData("u", new[] { "USD" })]
    [InlineData("50%", new[] { "XPC" })]
    [InlineData("5_", new string[0])]
    [InlineData("%", new string[0])]
    [InlineData("zz", new string[0])]
    public async Task QIsAPrefixOfTheCodeOrNameIgnoringCaseAndMatchedLiterally(string q, string[] expected)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);
        await CatalogData.AddCurrencyAsync(app, Tenant, "CHF", "Swiss franc");
        await CatalogData.AddCurrencyAsync(app, Tenant, "GBP", "Pound sterling");
        await CatalogData.AddCurrencyAsync(app, Tenant, "XPC", "50% coin");

        var response = await SendAsync(app, HttpMethod.Get, admin, $"/currencies?includeTotal=true&q={Uri.EscapeDataString(q)}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Cancellation));
        var body = await JsonAsync(response);

        Assert.Equal(expected, body.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("code").GetString()));
        Assert.Equal(expected.Length, body.GetProperty("total").GetInt32());
        Assert.Equal("EUR", body.GetProperty("defaultCurrency").GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("?size=0", "size")]
    [InlineData("?size=101", "size")]
    public async Task AnInvalidPageRequestIsAValidationError(string query, string field)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        var response = await SendAsync(app, HttpMethod.Get, admin, "/currencies" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await JsonAsync(response)).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task AQLongerThanANameIsAValidationError()
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        var response = await SendAsync(app, HttpMethod.Get, admin, "/currencies?q=" + new string('a', 101));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await JsonAsync(response)).GetProperty("errors").TryGetProperty("q", out _));
    }

    [Theory]
    [InlineData("not-a-cursor")]
    [InlineData("e30")]
    public async Task AMalformedCursorIsRefused(string after)
    {
        await using var app = await MigratedAsync();
        var admin = await AdminAsync(app);

        await AssertProblemAsync(await SendAsync(app, HttpMethod.Get, admin, $"/currencies?after={after}"), HttpStatusCode.UnprocessableEntity, "invalid-cursor");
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
