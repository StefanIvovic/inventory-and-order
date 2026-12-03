namespace Inventory.Api.Authorization;

public static class InventoryRoles
{
    public const string Viewer = "inventory.viewer";
    public const string Operator = "inventory.operator";
    public const string Manager = "inventory.manager";

    public static IReadOnlyList<string> All { get; } = [Viewer, Operator, Manager];
}
