namespace Product.Api.Authorization;

public static class ProductPermissions
{
    public const string RolesView = "product.roles.view";
    public const string RolesAssign = "product.roles.assign";
    public const string ProductsView = "product.products.view";
    public const string ProductsManage = "product.products.manage";
    public const string SettingsManage = "product.settings.manage";
    public const string CatalogView = "product.catalog.view";

    public static IReadOnlyList<string> All { get; } = [RolesView, RolesAssign, ProductsView, ProductsManage, SettingsManage, CatalogView];

    public static IReadOnlyDictionary<string, string> DisplayNames { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [RolesView] = "View roles",
            [RolesAssign] = "Assign roles",
            [ProductsView] = "View products",
            [ProductsManage] = "Manage products",
            [SettingsManage] = "Manage settings",
            [CatalogView] = "View the catalog",
        };
}
