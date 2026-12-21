using System.Net;
using System.Net.Http.Headers;
using BuildingBlocks.AspNetCore;
using BuildingBlocks.Messaging;
using BuildingBlocks.Testing;
using Identity.Contracts;
using Inventory.Contracts;
using Order.Api.Persistence;
using Product.Contracts;
using JasperFx.CodeGeneration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Wolverine;

namespace Order.Tests;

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
    public async Task AProductAndItsAvailabilityPublishedByProductAndInventoryFillTheCopyThroughTheBroker()
    {
        await using var app = await MigratedAsync();
        using var product = await StartPublisherAsync("product", options => options.PublishEvent<ProductCreated>());
        using var inventory = await StartPublisherAsync("inventory", options => options.PublishEvent<ProductAvailabilityChanged>());
        var id = Guid.NewGuid();

        await PublishAsync(product, ProductCopyEventTests.Event("created", id, 1, "Lamp"));
        await PublishAsync(inventory, ProductCopyEventTests.Availability(id, 4, 1));

        await Eventually.TrueAsync(
            async () => await ProductCopyEventTests.CopyAsync(app, id) == "SKU-1|Lamp|12.3456|EUR|True|1|4|1",
            "the product copy is filled through the broker",
            30);
    }

    [Fact]
    public async Task InventorysReplyPublishedThroughTheBrokerConfirmsTheOrder()
    {
        await using var app = await MigratedAsync();
        using var inventory = await StartPublisherAsync("inventory", options => options.PublishEvent<StockReserved>());
        var (order, _, _) = await ReservationReplyTests.PlacedAsync(app);

        await PublishAsync(inventory, new StockReserved(Tenant, order));

        await Eventually.TrueAsync(
            async () => await app.ScalarAsync<bool>("SELECT \"ConfirmedAt\" IS NOT NULL FROM orders WHERE \"Id\" = @id", ("id", order)),
            "the order is confirmed through the broker",
            30);
    }

    [Fact]
    public async Task ATenantCreatedThatLosesTheRaceToAddItsUserStillGrantsTheAdmin()
    {
        var database = await containers.Postgres.CreateDatabaseAsync(Cancellation);
        await using var app = await OrderApp.StartAsync(
            containers,
            database,
            broker.ConnectionString,
            services => services.ConfigureDbContext<OrderDbContext>(options => options.AddInterceptors(new ConcurrentLocalUserInsert(database, Tenant))));
        await app.WaitUntilMigratedAsync();
        using var identity = await StartPublisherAsync("identity", options => options.PublishEvent<TenantCreated>());
        var admin = Guid.NewGuid();

        await PublishAsync(identity, new TenantCreated(Tenant, admin));

        await Eventually.TrueAsync(async () => (await GetRolesAsync(app, admin)).StatusCode == HttpStatusCode.OK, "the admin is granted after the lost race", 30);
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
        await Eventually.TrueAsync(async () => (await channel.BasicGetAsync("order.dead-letters", autoAck: true, Cancellation)) is not null, "the message reaches order.dead-letters", 30);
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

    private static async Task<HttpResponseMessage> GetRolesAsync(OrderApp app, Guid user)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/roles");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", OrderApp.StaffToken(user, Tenant));
        return await client.SendAsync(request, Cancellation);
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers, rabbitMq: broker.ConnectionString);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
