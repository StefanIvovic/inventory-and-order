namespace Inventory.Api.Authorization;

public static class InventoryRoles
{
    public const string Viewer = "inventory.viewer";
    public const string Operator = "inventory.operator";
    public const string Manager = "inventory.manager";

    private static readonly IReadOnlyList<string> ViewerPermissions = [InventoryPermissions.WarehousesView, InventoryPermissions.StockView];

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Tenant { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [Manager] = InventoryPermissions.All,
            [Operator] = [.. ViewerPermissions, InventoryPermissions.StockManage],
            [Viewer] = ViewerPermissions,
        };

    public static IReadOnlyDictionary<string, string> DisplayNames { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Manager] = "Manager",
            [Operator] = "Operator",
            [Viewer] = "Viewer",
        };

    public static IEnumerable<string> PermissionsOf(string role) =>
        Tenant.TryGetValue(role, out var permissions) ? permissions : [];
}
