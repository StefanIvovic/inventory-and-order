using BuildingBlocks.Core.Handlers;
using Inventory.Api.Persistence;
using Product.Contracts;

namespace Inventory.Api.Features.ProductCopies.OnProductUpdated;

public sealed class ProductUpdatedHandler(IEventContext context, InventoryDbContext db) : MessageHandler<InventoryDbContext>(context, db)
{
    public async Task Handle(ProductUpdated message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var change = new ProductChange(nameof(ProductUpdated), message.TenantId, message.ProductId, message.Version, message.Sku, message.Name, message.Status);
        await change.ApplyAsync(Db, Tenant, cancellationToken);
    }
}
