using BuildingBlocks.Lookups;

namespace Inventory.Api.Stock;

public static class WarehouseStatuses
{
    public const string TypeCode = "warehouse-status";
    public const string Active = "active";
    public const string Inactive = "inactive";

    public static readonly LookupValueDefinition ActiveValue = new(Guid.Parse("2d7f4b19-8c3e-4a62-9e05-b1a6d3c8f074"), Active, "Active");
    public static readonly LookupValueDefinition InactiveValue = new(Guid.Parse("c6e81a3f-4d92-4b7c-8a15-0f3b9e2d6c48"), Inactive, "Inactive");

    public static readonly LookupTypeDefinition Type = new(
        Guid.Parse("9f3a6c1e-2b7d-4e58-b4a0-6c1e8d2f3a97"), TypeCode, "Warehouse status", ActiveValue, InactiveValue);

    public static string CodeOf(Guid id) =>
        Type.Values.SingleOrDefault(v => v.Id == id)?.Code
        ?? throw new ArgumentException($"'{id}' is not a warehouse status id.", nameof(id));
}
