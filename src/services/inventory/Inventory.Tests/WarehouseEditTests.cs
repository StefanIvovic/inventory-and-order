using System.Net;
using Inventory.Api.Authorization;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public sealed class WarehouseEditTests(ContainersFixture containers)
{
    [Fact]
    public async Task TheManagerChangesNameAndAddressButNeverTheCode()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var id = await CreateAsync(app, manager, "Main-1");

        var response = await SendAsync(app, HttpMethod.Put, manager, $"/warehouses/{id}", new { name = " North hall ", address = " Quay 7 ", code = "Main-1" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var item = await JsonAsync(response);
        Assert.Equal(
            $"{id}|Main-1|North hall|Quay 7|active|True|True",
            $"{item.GetProperty("id")}|{item.GetProperty("code")}|{item.GetProperty("name")}|{item.GetProperty("address")}|{item.GetProperty("status")}|{item.GetProperty("actions").GetProperty("canEdit")}|{item.GetProperty("actions").GetProperty("canDeactivate")}");
        Assert.Equal(
            "Main-1|MAIN-1|North hall|NORTH HALL|Quay 7",
            await app.ScalarAsync<string>("SELECT \"Code\" || '|' || \"NormalizedCode\" || '|' || \"Name\" || '|' || \"NormalizedName\" || '|' || \"Address\" FROM warehouses WHERE \"Id\" = @id", ("id", id)));
    }

    [Fact]
    public async Task TheCodeMayBeLeftOut()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var id = await CreateAsync(app, manager, "Main-1");

        var response = await SendAsync(app, HttpMethod.Put, manager, $"/warehouses/{id}", new { name = "North hall", address = "Quay 7" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Main-1|North hall", await app.ScalarAsync<string>("SELECT \"Code\" || '|' || \"Name\" FROM warehouses WHERE \"Id\" = @id", ("id", id)));
    }

    [Theory]
    [InlineData("MAIN-1")]
    [InlineData("Main-2")]
    public async Task ADifferentCodeIsRefused(string code)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var id = await CreateAsync(app, manager, "Main-1");

        await AssertProblemAsync(
            await SendAsync(app, HttpMethod.Put, manager, $"/warehouses/{id}", new { name = "North hall", address = "Quay 7", code }),
            HttpStatusCode.UnprocessableEntity,
            "code-immutable");
        Assert.Equal("Main-1|Name Main-1", await app.ScalarAsync<string>("SELECT \"Code\" || '|' || \"Name\" FROM warehouses WHERE \"Id\" = @id", ("id", id)));
    }

    public static TheoryData<string, object> Invalid => new()
    {
        { "name", new { name = "  ", address = "A" } },
        { "name", new { name = new string('n', 201), address = "A" } },
        { "address", new { name = "N", address = "  " } },
        { "address", new { name = "N", address = new string('a', 501) } },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task InvalidFieldsAreValidationErrors(string field, object body)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var id = await CreateAsync(app, manager, "Main-1");

        await AssertValidationAsync(await SendAsync(app, HttpMethod.Put, manager, $"/warehouses/{id}", body), field);
        Assert.Equal("Name Main-1", await app.ScalarAsync<string>("SELECT \"Name\" FROM warehouses WHERE \"Id\" = @id", ("id", id)));
    }

    [Fact]
    public async Task AnUnknownOrAnotherTenantsWarehouseIsNotFound()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var other = await StaffAsync(app, tenant: "globex");
        var theirs = await CreateAsync(app, other, "G", tenant: "globex");

        foreach (var id in new[] { Guid.NewGuid(), theirs })
        {
            await AssertProblemAsync(
                await SendAsync(app, HttpMethod.Put, manager, $"/warehouses/{id}", new { name = "N", address = "A" }),
                HttpStatusCode.NotFound,
                "not-found");
        }

        Assert.Equal("Name G", await app.ScalarAsync<string>("SELECT \"Name\" FROM warehouses WHERE \"Id\" = @id", ("id", theirs)));
    }

    [Theory]
    [InlineData(InventoryRoles.Viewer)]
    [InlineData(InventoryRoles.Operator)]
    public async Task ViewerAndOperatorCannotChange(string role)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app);
        var user = await StaffAsync(app, role);
        var id = await CreateAsync(app, manager, "Main-1");

        await AssertProblemAsync(
            await SendAsync(app, HttpMethod.Put, user, $"/warehouses/{id}", new { name = "N", address = "A" }),
            HttpStatusCode.Forbidden,
            "permission-denied");
        Assert.Equal("Name Main-1", await app.ScalarAsync<string>("SELECT \"Name\" FROM warehouses WHERE \"Id\" = @id", ("id", id)));
    }

    private async Task<InventoryApp> MigratedAsync()
    {
        var app = await InventoryApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
