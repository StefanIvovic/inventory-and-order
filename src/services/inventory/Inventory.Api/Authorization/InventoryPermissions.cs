namespace Inventory.Api.Authorization;

public static class InventoryPermissions
{
    public const string RolesView = "inventory.roles.view";
    public const string RolesAssign = "inventory.roles.assign";
    public const string WarehousesView = "inventory.warehouses.view";
    public const string WarehousesManage = "inventory.warehouses.manage";
    public const string StockView = "inventory.stock.view";
    public const string StockManage = "inventory.stock.manage";

    public static IReadOnlyList<string> All { get; } = [RolesView, RolesAssign, WarehousesView, WarehousesManage, StockView, StockManage];

    public static IReadOnlyDictionary<string, string> DisplayNames { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [RolesView] = "View Inventory roles",
            [RolesAssign] = "Assign Inventory roles",
            [WarehousesView] = "View warehouses",
            [WarehousesManage] = "Manage warehouses",
            [StockView] = "View stock",
            [StockManage] = "Receive and adjust stock",
        };
}
