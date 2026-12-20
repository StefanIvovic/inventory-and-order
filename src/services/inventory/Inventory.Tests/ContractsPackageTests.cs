using System.Reflection;
using System.Text.RegularExpressions;
using Wolverine.Attributes;

namespace Inventory.Tests;

public sealed partial class ContractsPackageTests
{
    private static readonly Assembly Contracts = Assembly.Load("Inventory.Contracts");

    public static TheoryData<string, string> Shapes => new()
    {
        { "StockChanged", "TenantId:String,ProductId:Guid,Sku:String,WarehouseId:Guid,WarehouseCode:String,EntryId:Guid,WarehouseOnHand:Int64,ProductOnHand:Int64,Version:Int64" },
        { "ReserveStock", "TenantId:String,OrderId:Guid,Lines:IReadOnlyList`1[ReservationLine]" },
        { "ReservationLine", "ProductId:Guid,Quantity:Int64" },
        { "ReleaseReservation", "TenantId:String,OrderId:Guid" },
        { "StockReserved", "TenantId:String,OrderId:Guid" },
        { "StockReservationRejected", "TenantId:String,OrderId:Guid,Shortages:IReadOnlyList`1[ReservationShortage]" },
        { "ReservationShortage", "ProductId:Guid,Requested:Int64,Available:Int64" },
        { "ProductAvailabilityChanged", "TenantId:String,ProductId:Guid,Sku:String,OnHand:Int64,Reserved:Int64,Available:Int64,Version:Int64" },
    };

    [Fact]
    public void ContractsReferenceOnlyTheBaseLibraryAndWolverineForTheirIdentity()
    {
        var references = Contracts.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.All(references, name => Assert.True(name is "netstandard" or "Wolverine" || name.StartsWith("System", StringComparison.Ordinal), name));
    }

    [Fact]
    public void ContractsHoldExactlyTheInventoryMessagesWithVersionedIdentities()
    {
        var identities = Contracts.GetExportedTypes()
            .Select(t => t.GetCustomAttribute<MessageIdentityAttribute>()?.Alias)
            .OfType<string>()
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            [
                "inventory.product-availability-changed.v1",
                "inventory.release-reservation.v1",
                "inventory.reserve-stock.v1",
                "inventory.stock-changed.v1",
                "inventory.stock-reservation-rejected.v1",
                "inventory.stock-reserved.v1",
            ],
            identities);
        Assert.All(identities, identity => Assert.Matches(IdentityFormat(), identity));
    }

    [Fact]
    public void EveryExportedTypeIsAMessageOrALineOfOne()
    {
        Assert.Equal(
            Shapes.Select(row => row.Data.Item1).Order(StringComparer.Ordinal),
            Contracts.GetExportedTypes().Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void EachRecordHasTheAgreedProperties(string name, string properties)
    {
        var type = Contracts.GetExportedTypes().Single(t => t.Name == name);

        Assert.True(type.IsSealed, name);
        Assert.Equal(properties, string.Join(',', type.GetProperties().Where(p => p.Name != "EqualityContract").Select(p => $"{p.Name}:{TypeName(p.PropertyType)}")));
    }

    private static string TypeName(Type type) =>
        type.IsGenericType ? $"{type.Name}[{string.Join(',', type.GetGenericArguments().Select(TypeName))}]" : type.Name;

    [GeneratedRegex(@"^[a-z][a-z0-9]*\.[a-z][a-z0-9-]*\.v[1-9][0-9]*$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityFormat();
}
