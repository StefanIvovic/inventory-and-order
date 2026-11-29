namespace Product.Api.Authorization;

public static class ProductPermissions
{
    public const string RolesView = "product.roles.view";
    public const string RolesAssign = "product.roles.assign";

    public static IReadOnlyList<string> All { get; } = [RolesView, RolesAssign];

    public static IReadOnlyDictionary<string, string> DisplayNames { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [RolesView] = "View roles",
            [RolesAssign] = "Assign roles",
        };
}
