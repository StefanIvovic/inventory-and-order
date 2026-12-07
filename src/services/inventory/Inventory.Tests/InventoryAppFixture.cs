using BuildingBlocks.Testing;
using Inventory.Api.Persistence;
using JasperFx.CommandLine;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Wolverine;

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

    private readonly Action<IServiceCollection>? testServices;

    private InventoryApp(Dictionary<string, string?> settings, Action<IServiceCollection>? testServices)
    {
        this.settings = settings;
        this.testServices = testServices;
    }

    public string Database => settings["ConnectionStrings:Inventory"]!;

    public static string StaffToken(Guid userId, string tenantId) => TestTokens.For(userId, tenantId, audience: Audience);

    public static string CustomerToken(Guid userId, string tenantId) => TestTokens.For(userId, tenantId, BuildingBlocks.Core.Identity.UserType.Customer, Audience);

    public static async Task<InventoryApp> StartAsync(ContainersFixture containers, string? connectionString = null, string? rabbitMq = null, Action<IServiceCollection>? testServices = null)
    {
        ArgumentNullException.ThrowIfNull(containers);
        var database = connectionString ?? await containers.Postgres.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        var app = new InventoryApp(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["ConnectionStrings:Inventory"] = database,
            ["RabbitMq:Uri"] = rabbitMq ?? containers.RabbitMq.ConnectionString,
            ["Authentication:Authority"] = TestTokens.Issuer,
            ["Authentication:Audience"] = Audience,
            ["Authentication:RequireHttpsMetadata"] = "false",
        }, testServices);
        try
        {
            _ = app.Server;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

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

    public async Task AssignAsync(string tenantId, Guid userId, string role)
    {
        await AddLocalUserAsync(tenantId, userId);
        await AssignWithoutLocalUserAsync(tenantId, userId, role);
    }

    public async Task AssignWithoutLocalUserAsync(string tenantId, Guid userId, string role) =>
        await ExecuteAsync(
            "INSERT INTO role_assignments (\"TenantId\", \"UserId\", \"Role\", \"AssignedAt\") VALUES (@tenant, @user, @role, now())",
            ("tenant", tenantId), ("user", userId), ("role", role));

    public async Task AddLocalUserAsync(string tenantId, Guid userId, string? userType = "staff", bool disabled = false) =>
        await ExecuteAsync(
            "INSERT INTO local_users (\"TenantId\", \"UserId\", \"UserType\", \"Email\", \"IsDisabled\") VALUES (@tenant, @user, @type, NULL, @disabled) ON CONFLICT DO NOTHING",
            ("tenant", tenantId), ("user", userId), ("type", (object?)userType ?? DBNull.Value), ("disabled", disabled));

    public async Task InvokeAsync(string tenantId, object message)
    {
        ArgumentNullException.ThrowIfNull(message);
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeForTenantAsync(tenantId, message, TestContext.Current.CancellationToken);
    }

    public async Task<string[]> RolesOfAsync(string tenantId, Guid userId)
    {
        await using var connection = new NpgsqlConnection(Database);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT \"Role\" FROM role_assignments WHERE \"TenantId\" = @tenant AND \"UserId\" = @user ORDER BY \"Role\"",
            connection);
        command.Parameters.AddWithValue("tenant", tenantId);
        command.Parameters.AddWithValue("user", userId);
        var roles = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            roles.Add(reader.GetString(0));
        }

        return [.. roles];
    }

    public async Task<LocalUserRow?> FindLocalUserAsync(string tenantId, Guid userId)
    {
        await using var connection = new NpgsqlConnection(Database);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT \"UserType\", \"Email\", \"IsDisabled\" FROM local_users WHERE \"TenantId\" = @tenant AND \"UserId\" = @user",
            connection);
        command.Parameters.AddWithValue("tenant", tenantId);
        command.Parameters.AddWithValue("user", userId);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        if (!await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            return null;
        }

        return new LocalUserRow(
            reader.IsDBNull(0) ? null : reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.GetBoolean(2));
    }

    public async Task<T?> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(Database);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        var result = await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
        return result is null or DBNull ? default : (T)result;
    }

    public Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters) => ExecuteAsync(TimeSpan.FromSeconds(30), sql, parameters);

    public async Task ExecuteAsync(TimeSpan timeout, string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(Database);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = (int)timeout.TotalSeconds };
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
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
        builder.ConfigureTestServices(services =>
        {
            services.AddTestTokenValidation(Audience);
            testServices?.Invoke(services);
        });
    }
}

public sealed record LocalUserRow(string? UserType, string? Email, bool IsDisabled);
