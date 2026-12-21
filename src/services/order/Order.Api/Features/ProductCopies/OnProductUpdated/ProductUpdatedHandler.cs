using BuildingBlocks.Core.Handlers;
using Order.Api.Persistence;
using Product.Contracts;

namespace Order.Api.Features.ProductCopies.OnProductUpdated;

public sealed class ProductUpdatedHandler(IEventContext context, OrderDbContext db) : MessageHandler<OrderDbContext>(context, db)
{
    public async Task Handle(ProductUpdated message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var change = new ProductChange(nameof(ProductUpdated), message.TenantId, message.ProductId, message.Version, message.Sku, message.Name, message.Price, message.Currency, message.Status);
        await change.ApplyAsync(Db, Tenant, cancellationToken);
    }
}
