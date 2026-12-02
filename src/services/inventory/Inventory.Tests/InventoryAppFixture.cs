using BuildingBlocks.Testing;
using Inventory.Api.Persistence;
using JasperFx.CommandLine;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

[assembly: AssemblyFixture(typeof(Inventory.Tests.ContainersFixture))]

namespace Inventory.Tests;

public sealed class ContainersFixture : IAsyncLifetime
{
    public PostgresFixture Postgres { get; } = new();

    public RabbitMqFixture RabbitMq { get; } = new();

    public async ValueTask InitializeAsync()
    {
        JasperFxEnvironment.AutoStartHost = true;
        await Postgres.InitializeAsync();
        await RabbitMq.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await RabbitMq.DisposeAsync();
        await Postgres.DisposeAsync();
    }
}

public sealed class InventoryApp : WebApplicationFactory<Program>
{
    public const string Audience = "inventory";

    private readonly Dictionary<string, string?> settings;

    private InventoryApp(Dictionary<string, string?> settings)
    {
        this.settings = settings;
    }

    public string Database => settings["ConnectionStrings:Inventory"]!;

    public static async Task<InventoryApp> StartAsync(ContainersFixture containers, string? connectionString = null)
    {
        ArgumentNullException.ThrowIfNull(containers);
        var database = connectionString ?? await containers.Postgres.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        var app = new InventoryApp(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["ConnectionStrings:Inventory"] = database,
            ["RabbitMq:Uri"] = containers.RabbitMq.ConnectionString,
            ["Authentication:Authority"] = TestTokens.Issuer,
            ["Authentication:Audience"] = Audience,
            ["Authentication:RequireHttpsMetadata"] = "false",
        });
        _ = app.Server;
        return app;
    }

    public async Task WaitUntilMigratedAsync()
    {
        var state = Services.GetRequiredService<MigrationState>();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(60);
        while (!state.Applied && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.True(state.Applied, "Inventory migrations did not finish within 60 seconds.");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        using var connection = new NpgsqlConnection(Database);
        NpgsqlConnection.ClearPool(connection);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services => services.AddTestTokenValidation(Audience));
    }
}
