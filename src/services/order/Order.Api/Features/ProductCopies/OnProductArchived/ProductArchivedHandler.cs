using BuildingBlocks.Core.Handlers;
using Order.Api.Persistence;
using Product.Contracts;

namespace Order.Api.Features.ProductCopies.OnProductArchived;

public sealed class ProductArchivedHandler(IEventContext context, OrderDbContext db) : MessageHandler<OrderDbContext>(context, db)
{
    public async Task Handle(ProductArchived message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var change = new ProductChange(nameof(ProductArchived), message.TenantId, message.ProductId, message.Version, message.Sku, message.Name, message.Price, message.Currency, message.Status);
        await change.ApplyAsync(Db, Tenant, cancellationToken);
    }
}
