using BuildingBlocks.Core.Handlers;
using Inventory.Api.Persistence;
using Product.Contracts;

namespace Inventory.Api.Features.ProductCopies.OnProductRestored;

public sealed class ProductRestoredHandler(IEventContext context, InventoryDbContext db) : MessageHandler<InventoryDbContext>(context, db)
{
    public async Task Handle(ProductRestored message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var change = new ProductChange(nameof(ProductRestored), message.TenantId, message.ProductId, message.Version, message.Sku, message.Name, message.Status);
        await change.ApplyAsync(Db, Tenant, cancellationToken);
    }
}
