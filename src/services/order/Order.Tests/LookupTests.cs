using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Lookups;
using BuildingBlocks.Testing;
using Order.Api.Ordering;
using Npgsql;

namespace Order.Tests;

public sealed class LookupTests(ContainersFixture containers)
{
    private static readonly string[] SeededRows =
    [
        "order-status|cancelled|Cancelled",
        "order-status|confirmed|Confirmed",
        "order-status|rejected|Rejected",
        "order-status|waiting-for-stock|Waiting for stock",
    ];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheOrderStatusTypeIsSeededOnStartAtFixedIds()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(SeededRows, await RowsAsync(app.Database));
        Assert.Equal([(OrderStatuses.TypeCode, Guid.Parse("6c984e3a-8800-4a21-b43c-ae06401a7ec6"))], await TypeIdsAsync(app.Database));
        Assert.Equal(
            OrderLookups.Catalog.Types.SelectMany(t => t.Values).Select(v => v.Id).Order(),
            (await ValueIdsAsync(app.Database)).Order());
    }

    [Fact]
    public async Task StartingAgainOnTheSameDatabaseChangesNothing()
    {
        string database;
        await using (var first = await MigratedAsync())
        {
            database = first.Database;
        }

        await using var second = await OrderApp.StartAsync(containers, database);
        await second.WaitUntilMigratedAsync();

        Assert.Equal(SeededRows, await RowsAsync(database));
        Assert.Equal(
            OrderLookups.Catalog.Types.SelectMany(t => t.Values).Select(v => v.Id).Order(),
            (await ValueIdsAsync(database)).Order());
    }

    [Fact]
    public async Task StartIsRefusedWhenAValueCannotBeSeeded()
    {
        string database;
        await using (var first = await MigratedAsync())
        {
            database = first.Database;
            await first.ExecuteAsync("DELETE FROM lookup_values WHERE \"Id\" = @id", ("id", OrderStatuses.RejectedValue.Id));
            await first.ExecuteAsync(
                "INSERT INTO lookup_values (\"Id\", \"Code\", \"Name\", \"LookupTypeId\") VALUES (@id, 'rejected', 'Rejected', @type)",
                ("id", Guid.NewGuid()), ("type", OrderStatuses.Type.Id));
        }

        var failure = await Assert.ThrowsAnyAsync<Exception>(async () => await OrderApp.StartAsync(containers, database));

        Assert.Contains(Chain(failure), e => e is LookupSeedException);
    }

    public static TheoryData<string> Callers => ["staff", "customer", "platform"];

    [Fact]
    public async Task TheOrderStatusesAreListedByName()
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, OrderStatuses.TypeCode, OrderApp.StaffToken(Guid.NewGuid(), "acme"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["cancelled|Cancelled", "confirmed|Confirmed", "rejected|Rejected", "waiting-for-stock|Waiting for stock"], await ItemsAsync(response));
    }

    [Theory]
    [MemberData(nameof(Callers))]
    public async Task EverySignedInUserReadsTheValues(string caller)
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        var token = caller switch
        {
            "staff" => OrderApp.StaffToken(user, "acme"),
            "customer" => OrderApp.CustomerToken(user, "acme"),
            _ => TestTokens.Platform(user, OrderApp.Audience),
        };

        var response = await GetAsync(app, OrderStatuses.TypeCode, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(4, (await ItemsAsync(response)).Count);
    }

    [Fact]
    public async Task AnUnknownTypeIs404()
    {
        await using var app = await MigratedAsync();

        var response = await GetAsync(app, "warehouse-status", OrderApp.StaffToken(Guid.NewGuid(), "acme"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(LookupReader.TypeNotFoundCode, problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task AnonymousCallerIs401()
    {
        await using var app = await MigratedAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(app, OrderStatuses.TypeCode, null)).StatusCode);
    }

    private static async Task<HttpResponseMessage> GetAsync(OrderApp app, string typeCode, string? token)
    {
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/lookups/{typeCode}/values");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await client.SendAsync(request, Cancellation);
    }

    private static async Task<List<string>> ItemsAsync(HttpResponseMessage response)
    {
        var page = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. page.GetProperty("items").EnumerateArray().Select(i => $"{i.GetProperty("code").GetString()}|{i.GetProperty("name").GetString()}")];
    }

    private static IEnumerable<Exception> Chain(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            yield return current;
            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions.SelectMany(Chain))
                {
                    yield return inner;
                }
            }
        }
    }

    private static Task<List<string>> RowsAsync(string database) => QueryAsync(
        database,
        "SELECT row FROM (SELECT t.\"Code\" || '|' || v.\"Code\" || '|' || v.\"Name\" AS row FROM lookup_values v JOIN lookup_types t ON t.\"Id\" = v.\"LookupTypeId\") r ORDER BY row COLLATE \"C\"",
        reader => reader.GetString(0));

    private static Task<List<(string, Guid)>> TypeIdsAsync(string database) => QueryAsync(
        database,
        "SELECT \"Code\", \"Id\" FROM lookup_types ORDER BY \"Code\" COLLATE \"C\"",
        reader => (reader.GetString(0), reader.GetGuid(1)));

    private static Task<List<Guid>> ValueIdsAsync(string database) => QueryAsync(
        database,
        "SELECT \"Id\" FROM lookup_values",
        reader => reader.GetGuid(0));

    private static async Task<List<T>> QueryAsync<T>(string database, string sql, Func<NpgsqlDataReader, T> read)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Cancellation);
        var rows = new List<T>();
        while (await reader.ReadAsync(Cancellation))
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    private async Task<OrderApp> MigratedAsync()
    {
        var app = await OrderApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
