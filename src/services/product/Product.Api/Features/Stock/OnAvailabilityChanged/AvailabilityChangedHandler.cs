using BuildingBlocks.Core.Handlers;
using Inventory.Contracts;
using Microsoft.EntityFrameworkCore;
using Product.Api.Features.LocalUsers;
using Product.Api.Persistence;

namespace Product.Api.Features.Stock.OnAvailabilityChanged;

public sealed class AvailabilityChangedHandler(IEventContext context, ProductDbContext db) : MessageHandler<ProductDbContext>(context, db)
{
    public async Task Handle(ProductAvailabilityChanged message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        IdentityEventTenant.EnsureMatches(Tenant, message.TenantId, nameof(ProductAvailabilityChanged));

        var product = await Db.Products
            .FromSql($"""SELECT * FROM products WHERE "TenantId" = {message.TenantId} AND "Id" = {message.ProductId} FOR UPDATE""")
            .SingleOrDefaultAsync(cancellationToken);

        product?.ApplyStock(message.Available, message.Version);
    }
}
