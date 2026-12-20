namespace Order.Api.Authorization;

public static class OrderRoles
{
    public const string Viewer = "order.viewer";
    public const string Manager = "order.manager";

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Tenant { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [Manager] = OrderPermissions.Staff,
            [Viewer] = [OrderPermissions.OrdersView],
        };

    public static IReadOnlyDictionary<string, string> DisplayNames { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Manager] = "Manager",
            [Viewer] = "Viewer",
        };

    public static IEnumerable<string> PermissionsOf(string role) =>
        Tenant.TryGetValue(role, out var permissions) ? permissions : [];
}
