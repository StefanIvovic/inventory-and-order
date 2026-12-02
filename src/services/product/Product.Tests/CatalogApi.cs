using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Contracts;
using Product.Api.Authorization;

namespace Product.Tests;

public static class CatalogApi
{
    public const string Tenant = "acme";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<Guid> AdminAsync(ProductApp app, string tenant = Tenant)
    {
        ArgumentNullException.ThrowIfNull(app);
        var admin = Guid.NewGuid();
        await app.InvokeAsync(tenant, new TenantCreated(tenant, admin));
        return admin;
    }

    public static async Task<Guid> ViewerAsync(ProductApp app, string tenant = Tenant)
    {
        ArgumentNullException.ThrowIfNull(app);
        var viewer = Guid.NewGuid();
        await app.AssignAsync(tenant, viewer, ProductRoles.Viewer);
        return viewer;
    }

    public static Task<HttpResponseMessage> SendAsync(ProductApp app, HttpMethod method, Guid caller, string path, object? body = null, string tenant = Tenant) =>
        SendWithTokenAsync(app, method, ProductApp.StaffToken(caller, tenant), path, body);

    public static Task<HttpResponseMessage> SendAsCustomerAsync(ProductApp app, HttpMethod method, Guid customer, string path, object? body = null, string tenant = Tenant) =>
        SendWithTokenAsync(app, method, ProductApp.CustomerToken(customer, tenant), path, body);

    public static async Task<HttpResponseMessage> SendWithTokenAsync(ProductApp app, HttpMethod method, string? token, string path, object? body = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(method, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Cancellation);
    }

    public static async Task<Guid> CreateAsync(ProductApp app, Guid caller, string sku, decimal price = 10m, string? currency = null, string? name = null, string tenant = Tenant)
    {
        var response = await SendAsync(app, HttpMethod.Post, caller, "/products", new { sku, name = name ?? $"Name {sku}", description = (string?)null, price, currency }, tenant);
        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancellation));
        return (await JsonAsync(response)).GetProperty("id").GetGuid();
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
