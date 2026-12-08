using BuildingBlocks.Core.Handlers;
using Inventory.Api.Persistence;
using Product.Contracts;

namespace Inventory.Api.Features.ProductCopies.OnProductCreated;

public sealed class ProductCreatedHandler(IEventContext context, InventoryDbContext db) : MessageHandler<InventoryDbContext>(context, db)
{
    public async Task Handle(ProductCreated message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var change = new ProductChange(nameof(ProductCreated), message.TenantId, message.ProductId, message.Version, message.Sku, message.Name, message.Status);
        await change.ApplyAsync(Db, Tenant, cancellationToken);
    }
}
