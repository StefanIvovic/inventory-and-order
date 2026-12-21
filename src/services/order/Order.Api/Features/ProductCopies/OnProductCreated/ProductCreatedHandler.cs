using BuildingBlocks.Core.Handlers;
using Order.Api.Persistence;
using Product.Contracts;

namespace Order.Api.Features.ProductCopies.OnProductCreated;

public sealed class ProductCreatedHandler(IEventContext context, OrderDbContext db) : MessageHandler<OrderDbContext>(context, db)
{
    public async Task Handle(ProductCreated message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var change = new ProductChange(nameof(ProductCreated), message.TenantId, message.ProductId, message.Version, message.Sku, message.Name, message.Price, message.Currency, message.Status);
        await change.ApplyAsync(Db, Tenant, cancellationToken);
    }
}
