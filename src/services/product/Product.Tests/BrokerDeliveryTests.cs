using System.Net;
using System.Net.Http.Headers;
using BuildingBlocks.AspNetCore;
using BuildingBlocks.Messaging;
using BuildingBlocks.Testing;
using Identity.Contracts;
using Inventory.Contracts;
using JasperFx.CodeGeneration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Wolverine;

namespace Product.Tests;

public sealed class BrokerDeliveryTests(ContainersFixture containers) : IAsyncLifetime
{
    private const string Tenant = "acme";
    private readonly RabbitMqFixture broker = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await broker.InitializeAsync();

    public async ValueTask DisposeAsync() => await broker.DisposeAsync();

    [Fact]
    public async Task ATenantCreatedPublishedByIdentityGrantsTheAdminThroughTheBroker()
    {
        await using var app = await MigratedAsync();
        using var identity = await StartPublisherAsync("identity", options =>
        {
            options.PublishEvent<TenantCreated>();
            options.PublishEvent<UserRegistered>();
        });
        var admin = Guid.NewGuid();

        await PublishAsync(identity, new TenantCreated(Tenant, admin));

        await Eventually.TrueAsync(async () => (await GetRolesAsync(app, admin)).StatusCode == HttpStatusCode.OK, "the admin is granted through the broker", 30);
    }

    [Fact]
    public async Task AnAvailabilityChangePublishedByInventorySetsTheAvailableThroughTheBroker()
    {
        await using var app = await MigratedAsync();
        using var inventory = await StartPublisherAsync("inventory", options => options.PublishEvent<ProductAvailabilityChanged>());
        var product = await AvailabilityEventTests.ProductAsync(app);

        await PublishAsync(inventory, AvailabilityEventTests.Changed(product, 6, 1));

        await Eventually.TrueAsync(async () => await AvailabilityEventTests.StockAsync(app, product) == "6|1|0", "the available is set through the broker", 30);
    }

    [Fact]
    public async Task AMessageNamingAnotherTenantIsDeadLetteredAndChangesNothing()
    {
        await using var app = await MigratedAsync();
        using var identity = await StartPublisherAsync("identity", options =>
        {
            options.PublishEvent<TenantCreated>();
            options.PublishEvent<UserRegistered>();
        });
        var user = Guid.NewGuid();

        await PublishAsync(identity, new UserRegistered(user, "globex", "staff", "x@globex.test"));

        await using var connection = await new ConnectionFactory { Uri = new Uri(broker.ConnectionString) }.CreateConnectionAsync(Cancellation);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: Cancellation);
        await Eventually.TrueAsync(async () => (await channel.BasicGetAsync("product.dead-letters", autoAck: true, Cancellation)) is not null, "the message reaches product.dead-letters", 30);
        Assert.Null(await app.FindLocalUserAsync(Tenant, user));
        Assert.Null(await app.FindLocalUserAsync("globex", user));
    }

    private async Task<IHost> StartPublisherAsync(string service, Action<WolverineOptions> publish)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddBuildingBlocks();
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        builder.UseWolverine(options =>
        {
            options.ApplicationAssembly = typeof(BrokerDeliveryTests).Assembly;
            options.UseBuildingBlocksMessaging(new MessagingSettings(service, database, new Uri(broker.ConnectionString)));
            options.Durability.Mode = DurabilityMode.Solo;
            options.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic;
            publish(options);
        });

        var host = builder.Build();
        await host.StartAsync(Cancellation);
        return host;
    }

    private static async Task PublishAsync(IHost publisher, object message)
    {
        await using var scope = publisher.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(message, new DeliveryOptions { TenantId = Tenant });
    }

    private static async Task<HttpResponseMessage> GetRolesAsync(ProductApp app, Guid user)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/roles");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ProductApp.StaffToken(user, Tenant));
        return await client.SendAsync(request, Cancellation);
    }

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers, rabbitMq: broker.ConnectionString);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
