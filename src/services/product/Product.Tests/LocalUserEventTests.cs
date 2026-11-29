using Identity.Contracts;
using Product.Api.Authorization;

namespace Product.Tests;

public sealed class LocalUserEventTests(ContainersFixture containers)
{
    private const string Tenant = "acme";

    [Fact]
    public async Task UserRegisteredRecordsTheTypeAndEmail()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();

        await app.InvokeAsync(Tenant, new UserRegistered(user, Tenant, "customer", "c@acme.test"));

        Assert.Equal(new LocalUserRow("customer", "c@acme.test", false), await app.FindLocalUserAsync(Tenant, user));
        Assert.Empty(await app.RolesOfAsync(Tenant, user));
    }

    [Fact]
    public async Task UserDisabledMarksTheUserDisabled()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();
        await app.InvokeAsync(Tenant, new UserRegistered(user, Tenant, "staff", "s@acme.test"));

        await app.InvokeAsync(Tenant, new UserDisabled(user, Tenant));

        Assert.Equal(new LocalUserRow("staff", "s@acme.test", true), await app.FindLocalUserAsync(Tenant, user));
    }

    public static TheoryData<string> Orders => ["CRD", "CDR", "RCD", "RDC", "DCR", "DRC", "RD", "DR", "CR", "RC", "CD", "DC"];

    [Theory]
    [MemberData(nameof(Orders))]
    public async Task EveryOrderOfTheThreeMessagesEndsInTheSameState(string order)
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();

        foreach (var message in order.Select(letter => MessageFor(letter, user)))
        {
            await app.InvokeAsync(Tenant, message);
        }

        var expected = new LocalUserRow("staff", order.Contains('R') ? "admin@acme.test" : null, order.Contains('D'));
        Assert.Equal(expected, await app.FindLocalUserAsync(Tenant, user));
        Assert.Equal(order.Contains('C') ? [ProductRoles.Administrator] : [], await app.RolesOfAsync(Tenant, user));
    }

    [Fact]
    public async Task EachMessageDeliveredTwiceGivesTheSameResult()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();

        foreach (var letter in "CCRRDD")
        {
            await app.InvokeAsync(Tenant, MessageFor(letter, user));
        }

        Assert.Equal(new LocalUserRow("staff", "admin@acme.test", true), await app.FindLocalUserAsync(Tenant, user));
        Assert.Equal([ProductRoles.Administrator], await app.RolesOfAsync(Tenant, user));
    }

    [Fact]
    public async Task ParallelDeliveriesForOneUserEndInTheSameState()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();

        var deliveries = Enumerable.Range(0, 10).SelectMany(_ => "CRD").Select(letter => app.InvokeAsync(Tenant, MessageFor(letter, user)));
        await Task.WhenAll(deliveries);

        Assert.Equal(new LocalUserRow("staff", "admin@acme.test", true), await app.FindLocalUserAsync(Tenant, user));
        Assert.Equal([ProductRoles.Administrator], await app.RolesOfAsync(Tenant, user));
    }

    [Fact]
    public async Task APayloadForAnotherTenantThanTheEnvelopeIsRefused()
    {
        await using var app = await MigratedAsync();
        var user = Guid.NewGuid();

        await Assert.ThrowsAnyAsync<Exception>(() => app.InvokeAsync(Tenant, new UserRegistered(user, "globex", "staff", "x@globex.test")));

        Assert.Null(await app.FindLocalUserAsync(Tenant, user));
        Assert.Null(await app.FindLocalUserAsync("globex", user));
    }

    private static object MessageFor(char letter, Guid user) => letter switch
    {
        'C' => new TenantCreated(Tenant, user),
        'R' => new UserRegistered(user, Tenant, "staff", "admin@acme.test"),
        'D' => new UserDisabled(user, Tenant),
        _ => throw new ArgumentOutOfRangeException(nameof(letter)),
    };

    private async Task<ProductApp> MigratedAsync()
    {
        var app = await ProductApp.StartAsync(containers);
        await app.WaitUntilMigratedAsync();
        return app;
    }
}
