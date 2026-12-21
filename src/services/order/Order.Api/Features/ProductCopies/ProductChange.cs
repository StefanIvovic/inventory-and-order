using BuildingBlocks.Core.Tenancy;
using Order.Api.Features.LocalUsers;
using Order.Api.Persistence;

namespace Order.Api.Features.ProductCopies;

public sealed record ProductChange(string Event, string TenantId, Guid ProductId, long Version, string Sku, string Name, decimal Price, string Currency, string Status)
{
    public const string ActiveStatus = "active";

    public async Task ApplyAsync(OrderDbContext db, ITenantContext tenant, CancellationToken cancellationToken)
    {
        IdentityEventTenant.EnsureMatches(tenant, TenantId, Event);
        var copy = await ProductCopyRows.LockAsync(db, TenantId, ProductId, cancellationToken);
        copy.ApplyProduct(Sku, Name, Price, Currency, string.Equals(Status, ActiveStatus, StringComparison.Ordinal), Version);
    }
}
