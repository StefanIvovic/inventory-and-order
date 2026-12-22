using System.Net;
using System.Text.Json;
using Inventory.Contracts;
using Order.Api.Authorization;
using Order.Api.Ordering;
using RabbitMQ.Client;
using static Order.Tests.MyOrdersTests;
using static Order.Tests.OrderApi;

namespace Order.Tests;

public sealed class CancelOrderTests(ContainersFixture containers)
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AManagerCancelsAConfirmedOrderAndInventoryIsAskedToRelease()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app, OrderRoles.Manager);
        var order = await OrderAsync(app, Guid.NewGuid(), 1001, Start, 2, OrderStatuses.ConfirmedValue.Id, email: "ann@acme.test");

        var response = await CancelAsync(app, manager, order);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await JsonAsync(response);
        Assert.Equal("cancelled", body.GetProperty("status").GetString());
        Assert.Equal("ann@acme.test", body.GetProperty("customerEmail").GetString());
        Assert.False(body.GetProperty("actions").GetProperty("canCancel").GetBoolean());
        Assert.Equal($"cancelled|{manager}|t", await app.ScalarAsync<string>(
            "SELECT v.\"Code\" || '|' || o.\"CancelledBy\" || '|' || (o.\"CancelledAt\" IS NOT NULL)::text::char FROM orders o JOIN lookup_values v ON v.\"Id\" = o.\"StatusId\" WHERE o.\"Id\" = @id",
            ("id", order)));

        var release = await ReleaseAsync(order);
        Assert.Equal(Tenant, release.TenantId);
    }

    [Theory]
    [InlineData("waiting-for-stock")]
    [InlineData("rejected")]
    [InlineData("cancelled")]
    public async Task AnOrderThatIsNotConfirmedIsNotCancellable(string status)
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app, OrderRoles.Manager);
        var order = await OrderAsync(app, Guid.NewGuid(), 1001, Start, 1, OrderStatuses.Find(status)!.Id);

        await AssertProblemAsync(await CancelAsync(app, manager, order), HttpStatusCode.UnprocessableEntity, "order-not-cancellable");

        Assert.Equal(status, await app.ScalarAsync<string>(
            "SELECT v.\"Code\" FROM orders o JOIN lookup_values v ON v.\"Id\" = o.\"StatusId\" WHERE o.\"Id\" = @id", ("id", order)));
    }

    [Fact]
    public async Task CancellingTwiceIsRefusedTheSecondTime()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app, OrderRoles.Manager);
        var order = await OrderAsync(app, Guid.NewGuid(), 1001, Start, 1, OrderStatuses.ConfirmedValue.Id);
        Assert.Equal(HttpStatusCode.OK, (await CancelAsync(app, manager, order)).StatusCode);

        await AssertProblemAsync(await CancelAsync(app, manager, order), HttpStatusCode.UnprocessableEntity, "order-not-cancellable");
    }

    [Fact]
    public async Task AnUnknownOrAnotherShopsOrderIsNotFound()
    {
        await using var app = await MigratedAsync();
        var manager = await StaffAsync(app, OrderRoles.Manager);
        var theirs = await OrderAsync(app, Guid.NewGuid(), 1001, Start, 1, OrderStatuses.ConfirmedValue.Id, tenant: "globex");

        await AssertProblemAsync(await CancelAsync(app, manager, Guid.NewGuid()), HttpStatusCode.NotFound, "not-found");
        await AssertProblemAsync(await CancelAsync(app, manager, theirs), HttpStatusCode.NotFound, "not-found");
    }

    [Fact]
    public async Task AViewerAndACustomerAreRefused()
    {
        await using var app = await MigratedAsync();
        var viewer = await StaffAsync(app, OrderRoles.Viewer);
        var order = await OrderAsync(app, Guid.NewGuid(), 1001, Start, 1, OrderStatuses.ConfirmedValue.Id);

        Assert.Equal(HttpStatusCode.Forbidden, (await CancelAsync(app, viewer, order)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsCustomerAsync(app, HttpMethod.Post, Guid.NewGuid(), $"/orders/{order}/cancel")).StatusCode);
        Assert.Equal("confirmed", await app.ScalarAsync<string>(
            "SELECT v.\"Code\" FROM orders o JOIN lookup_values v ON v.\"Id\" = o.\"StatusId\" WHERE o.\"Id\" = @id", ("id", order)));
    }

    private static Task<HttpResponseMessage> CancelAsync(OrderApp app, Guid staff, Guid order) =>
        SendAsync(app, HttpMethod.Post, staff, $"/orders/{order}/cancel");

    private async Task<ReleaseReservation> ReleaseAsync(Guid orderId)
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(containers.RabbitMq.ConnectionString) }.CreateConnectionAsync(Cancellation);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: Cancellation);
        ReleaseReservation? found = null;
        await Eventually.TrueAsync(
            async () =>
            {
                var message = await channel.BasicGetAsync("inventory", autoAck: true, Cancellation);
                if (message is null)
                {
                    return false;
                }

                if (JsonSerializer.Deserialize<ReleaseReservation>(message.Body.Span, Web) is { } release && release.OrderId == orderId)
                {
                    found = release;
                }

                return found is not null;
            },
            "ReleaseReservation reaches Inventory's queue",
            30);
        return found!;
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
