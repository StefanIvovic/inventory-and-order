using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Inventory.Api.Authorization;
using Inventory.Api.Stock;

namespace Inventory.Tests;

public static class WarehouseApi
{
    public const string Tenant = "acme";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<Guid> StaffAsync(InventoryApp app, string role = InventoryRoles.Manager, string tenant = Tenant)
    {
        ArgumentNullException.ThrowIfNull(app);
        var user = Guid.NewGuid();
        await app.AssignAsync(tenant, user, role);
        return user;
    }

    public static async Task<HttpResponseMessage> SendAsync(InventoryApp app, HttpMethod method, Guid caller, string path, object? body = null, string tenant = Tenant)
    {
        ArgumentNullException.ThrowIfNull(app);
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", InventoryApp.StaffToken(caller, tenant));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Cancellation);
    }

    public static async Task<Guid> CreateAsync(InventoryApp app, Guid caller, string code, string tenant = Tenant)
    {
        var response = await SendAsync(app, HttpMethod.Post, caller, "/warehouses", new { code, name = $"Name {code}", address = "Somewhere 1" }, tenant);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancellation));
        return (await JsonAsync(response)).GetProperty("id").GetGuid();
    }

    public static Task InsertAsync(InventoryApp app, string code, string? name = null, bool active = true, string tenant = Tenant)
    {
        ArgumentNullException.ThrowIfNull(app);
        name ??= $"Name {code}";
        return app.ExecuteAsync(
            "INSERT INTO warehouses (\"Id\", \"TenantId\", \"Code\", \"NormalizedCode\", \"Name\", \"NormalizedName\", \"Address\", \"StatusId\", \"CreatedAt\", \"UpdatedAt\") VALUES (gen_random_uuid(), @tenant, @code, upper(@code), @name, upper(@name), 'Somewhere 1', @status, now(), now())",
            ("tenant", tenant), ("code", code), ("name", name), ("status", active ? WarehouseStatuses.ActiveValue.Id : WarehouseStatuses.InactiveValue.Id));
    }

    public static Task DeactivateAsync(InventoryApp app, Guid id)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.ExecuteAsync("UPDATE warehouses SET \"StatusId\" = @status WHERE \"Id\" = @id", ("status", WarehouseStatuses.InactiveValue.Id), ("id", id));
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadAsStringAsync(Cancellation);
        Assert.True(response.StatusCode == status, $"{response.StatusCode}: {body}");
        Assert.Equal(code, JsonDocument.Parse(body).RootElement.GetProperty("code").GetString());
    }

    public static async Task AssertValidationAsync(HttpResponseMessage response, string field)
    {
        ArgumentNullException.ThrowIfNull(response);
        var body = await response.Content.ReadAsStringAsync(Cancellation);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{response.StatusCode}: {body}");
        var problem = JsonDocument.Parse(body).RootElement;
        Assert.Equal("validation-failed", problem.GetProperty("code").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), body);
    }
}
