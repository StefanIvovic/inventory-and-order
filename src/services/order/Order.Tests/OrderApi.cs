using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Order.Api.Authorization;

namespace Order.Tests;

public static class OrderApi
{
    public const string Tenant = "acme";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<Guid> StaffAsync(OrderApp app, string role = OrderRoles.Manager, string tenant = Tenant)
    {
        ArgumentNullException.ThrowIfNull(app);
        var user = Guid.NewGuid();
        await app.AssignAsync(tenant, user, role);
        return user;
    }

    public static Task<HttpResponseMessage> SendAsync(OrderApp app, HttpMethod method, Guid caller, string path, object? body = null, string tenant = Tenant) =>
        SendWithTokenAsync(app, method, OrderApp.StaffToken(caller, tenant), path, body);

    public static Task<HttpResponseMessage> SendAsCustomerAsync(OrderApp app, HttpMethod method, Guid caller, string path, object? body = null, string tenant = Tenant) =>
        SendWithTokenAsync(app, method, OrderApp.CustomerToken(caller, tenant), path, body);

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

    private static async Task<HttpResponseMessage> SendWithTokenAsync(OrderApp app, HttpMethod method, string token, string path, object? body)
    {
        ArgumentNullException.ThrowIfNull(app);
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Cancellation);
    }
}
