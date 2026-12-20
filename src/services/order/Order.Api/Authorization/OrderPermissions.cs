namespace Order.Api.Authorization;

public static class OrderPermissions
{
    public const string RolesView = "order.roles.view";
    public const string RolesAssign = "order.roles.assign";
    public const string OrdersView = "order.orders.view";
    public const string OrdersCancel = "order.orders.cancel";
    public const string CartManage = "order.cart.manage";
    public const string OrdersPlace = "order.orders.place";
    public const string MyOrdersView = "order.my-orders.view";

    public static IReadOnlyList<string> Staff { get; } = [RolesView, RolesAssign, OrdersView, OrdersCancel];

    public static IReadOnlyList<string> Customer { get; } = [CartManage, OrdersPlace, MyOrdersView];

    public static IReadOnlyDictionary<string, string> DisplayNames { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [RolesView] = "View Order roles",
            [RolesAssign] = "Assign Order roles",
            [OrdersView] = "View orders",
            [OrdersCancel] = "Cancel orders",
        };
}
