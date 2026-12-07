using System.Text.Json.Serialization;
using Inventory.Api.Persistence;

namespace Inventory.Api.Features.Warehouses;

public sealed record WarehouseActions(bool CanEdit, bool CanDeactivate);

public sealed record WarehouseItem(Guid Id, string Code, string Name, string Address, string Status, WarehouseActions Actions)
{
    public static WarehouseItem From(Warehouse warehouse, bool canManage)
    {
        ArgumentNullException.ThrowIfNull(warehouse);
        return new(
            warehouse.Id,
            warehouse.Code,
            warehouse.Name,
            warehouse.Address,
            warehouse.Status,
            WarehouseActionRules.For(canManage, warehouse.IsActive));
    }
}

public sealed record WarehouseListActions(bool CanCreate);

public sealed record WarehouseList(
    IReadOnlyList<WarehouseItem> Items,
    string? NextCursor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Total,
    WarehouseListActions Actions);

public static class WarehouseActionRules
{
    public static WarehouseActions For(bool canManage, bool isActive) => new(canManage && isActive, canManage && isActive);
}
