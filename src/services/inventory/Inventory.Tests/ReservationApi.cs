using Inventory.Api.Authorization;
using static Inventory.Tests.StockApi;
using static Inventory.Tests.WarehouseApi;

namespace Inventory.Tests;

public static class ReservationApi
{
    public const string Reserved = "inventory.stock-reserved.v1";
    public const string Rejected = "inventory.stock-reservation-rejected.v1";
    public const string Availability = "inventory.product-availability-changed.v1";

    public static async Task<(Guid Lamp, Guid Desk)> StockedAsync(InventoryApp app, long lamps, long desks)
    {
        var operatorId = await StaffAsync(app, InventoryRoles.Operator);
        var lamp = await ProductAsync(app, "LAMP");
        var desk = await ProductAsync(app, "DESK");
        var warehouse = await WarehouseAsync(app, "Main-1");
        await ReceivedAsync(app, operatorId, lamp, warehouse, lamps);
        await ReceivedAsync(app, operatorId, desk, warehouse, desks);
        return (lamp, desk);
    }

    public static Task<string?> StockOfAsync(InventoryApp app, Guid product)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.ScalarAsync<string>(
            "SELECT \"OnHand\" || '|' || \"Reserved\" || '|' || \"Version\" FROM product_stock WHERE \"ProductId\" = @product",
            ("product", product));
    }

    public static Task<string?> StatusOfAsync(InventoryApp app, Guid order)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.ScalarAsync<string>(
            "SELECT v.\"Code\" FROM reservations r JOIN lookup_values v ON v.\"Id\" = r.\"StatusId\" WHERE r.\"OrderId\" = @order",
            ("order", order));
    }
}
