using BuildingBlocks.Core.Handlers;
using BuildingBlocks.Validation;
using Inventory.Api.Authorization;
using Inventory.Api.Persistence;
using Inventory.Api.Stock;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Inventory.Api.Features.Stock.ReceiveStock;

public sealed class ReceiveStockHandler(IRequestContext context, InventoryDbContext db, ICommandValidation<ReceiveStock> validation)
    : CommandHandler<InventoryDbContext>(context, db)
{
    public async Task<(StockChangeOutcome, OutgoingMessages)> Handle(ReceiveStock command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Permissions.EnsureAsync(InventoryPermissions.StockManage, cancellationToken);
        var key = IdempotencyKey.Parse(command.IdempotencyKey);
        await validation.EnsureValidAsync(command, cancellationToken);

        var repeat = await RepeatAsync(key, command, cancellationToken);
        if (repeat is not null)
        {
            return (repeat, []);
        }

        var product = await Db.ProductCopies.SingleOrDefaultAsync(p => p.ProductId == command.ProductId, cancellationToken)
            ?? throw StockErrors.ProductNotFound();
        if (!product.IsActive)
        {
            throw StockErrors.ProductArchivedError();
        }

        var warehouse = await StockLock.ShareWarehouseAsync(Db, command.WarehouseId, cancellationToken)
            ?? throw WarehouseErrors.NotFound();
        if (!warehouse.IsActive)
        {
            throw StockErrors.WarehouseInactiveError();
        }

        var tenantId = Tenant.TenantId!;
        var productStock = await StockLock.LockProductAsync(Db, tenantId, product.ProductId, cancellationToken);
        repeat = await RepeatAsync(key, command, cancellationToken);
        if (repeat is not null)
        {
            return (repeat, []);
        }

        var now = Clock.GetUtcNow();
        var level = await StockLock.LevelAsync(Db, tenantId, product, warehouse, now, cancellationToken);
        var onHand = level.Receive(command.WholeQuantity, now);
        productStock.Apply(command.WholeQuantity);
        var entry = StockEntry.Received(product.ProductId, warehouse.Id, command.WholeQuantity, onHand, User.UserId, key, now);
        Db.StockEntries.Add(entry);
        return (new StockChangeOutcome(new StockChangeAnswer(entry.Id, onHand), Repeated: false), [StockEvents.Changed(tenantId, product, warehouse, entry, productStock), StockEvents.Availability(tenantId, product.Sku, productStock)]);
    }

    private Task<StockChangeOutcome?> RepeatAsync(Guid key, ReceiveStock command, CancellationToken cancellationToken) =>
        IdempotencyKey.RepeatOfAsync(Db, key, StockEntryKinds.ReceivedValue.Id, command.ProductId, command.WarehouseId, command.WholeQuantity, null, cancellationToken);
}
