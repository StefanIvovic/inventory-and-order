using System.Net;
using Inventory.Api.Authorization;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class WarehouseCreateTests(ContainersFixture containers)
{
    [Fact]
    public async Task TheManagerCreatesAnActiveWarehouse()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        var response = await SendAsync(app, HttpMethod.Post, manager, "/warehouses", new { code = "Main-1", name = " Main warehouse ", address = " Dock road 4 " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = await JsonAsync(response);
        var id = item.GetProperty("id").GetGuid();
        Assert.Equal($"/warehouses/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal(
            "Main-1|Main warehouse|Dock road 4|active|True|True",
            $"{item.GetProperty("code")}|{item.GetProperty("name")}|{item.GetProperty("address")}|{item.GetProperty("status")}|{item.GetProperty("actions").GetProperty("canEdit")}|{item.GetProperty("actions").GetProperty("canDeactivate")}");
        Assert.Equal(
            "MAIN-1|MAIN WAREHOUSE",
            await app.ScalarAsync<string>("SELECT \"NormalizedCode\" || '|' || \"NormalizedName\" FROM warehouses WHERE \"Id\" = @id", ("id", id)));
    }

    public static TheoryData<string, object> Invalid => new()
    {
        { "code", new { code = "", name = "N", address = "A" } },
        { "code", new { code = "has space", name = "N", address = "A" } },
        { "code", new { code = new string('C', 33), name = "N", address = "A" } },
        { "name", new { code = "C", name = "  ", address = "A" } },
        { "name", new { code = "C", name = new string('n', 201), address = "A" } },
        { "address", new { code = "C", name = "N", address = "  " } },
        { "address", new { code = "C", name = "N", address = new string('a', 501) } },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task InvalidFieldsAreValidationErrors(string field, object body)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Post, manager, "/warehouses", body), field);
        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM warehouses"));
    }

    [Fact]
    public async Task ACodeIsUniquePerTenantIgnoringCase()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var other = await StaffAsync(app, tenant: "globex");
        await CreateAsync(app, manager, "Main-1");

        await AssertProblemAsync(
            await SendAsync(app, HttpMethod.Post, manager, "/warehouses", new { code = "MAIN-1", name = "N", address = "A" }),
            HttpStatusCode.Conflict,
            "warehouse-code-taken");
        await CreateAsync(app, other, "MAIN-1", tenant: "globex");
    }

    [Fact]
    public async Task TwoConcurrentCreatesWithTheSameCodeGiveOneWarehouse()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            SendAsync(app, HttpMethod.Post, manager, "/warehouses", new { code = "RACE", name = "N", address = "A" })));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        await AssertProblemAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict), HttpStatusCode.Conflict, "warehouse-code-taken");
        Assert.Equal(1L, await app.ScalarAsync<long>("SELECT count(*) FROM warehouses"));
    }

    [Theory]
    [InlineData(InventoryRoles.Viewer)]
    [InlineData(InventoryRoles.Operator)]
    public async Task ViewerAndOperatorCannotCreate(string role)
    {
        await using var app = await MigratedAsync();
        var user = await StaffAsync(app, role);

        var response = await SendAsync(app, HttpMethod.Post, user, "/warehouses", new { code = "C", name = "N", address = "A" });

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "permission-denied");
        Assert.Equal(0L, await app.ScalarAsync<long>("SELECT count(*) FROM warehouses"));
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
