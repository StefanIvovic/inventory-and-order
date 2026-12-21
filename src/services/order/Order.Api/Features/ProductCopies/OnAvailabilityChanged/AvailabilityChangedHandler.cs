using BuildingBlocks.Core.Handlers;
using Inventory.Contracts;
using Order.Api.Features.LocalUsers;
using Order.Api.Persistence;

namespace Order.Api.Features.ProductCopies.OnAvailabilityChanged;

public sealed class AvailabilityChangedHandler(IEventContext context, OrderDbContext db) : MessageHandler<OrderDbContext>(context, db)
{
    public async Task Handle(ProductAvailabilityChanged message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        IdentityEventTenant.EnsureMatches(Tenant, message.TenantId, nameof(ProductAvailabilityChanged));
        var copy = await ProductCopyRows.LockAsync(Db, message.TenantId, message.ProductId, cancellationToken);
        copy.ApplyAvailability(message.Available, message.Version);
    }
}
