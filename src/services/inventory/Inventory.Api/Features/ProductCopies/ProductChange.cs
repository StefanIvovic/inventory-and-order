using BuildingBlocks.Core.Tenancy;
using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Features.ProductCopies;

public sealed record ProductChange(string Event, string TenantId, Guid ProductId, long Version, string Sku, string Name, string Status)
{
    public const string ActiveStatus = "active";

    public bool IsActive => string.Equals(Status, ActiveStatus, StringComparison.Ordinal);

    public async Task ApplyAsync(InventoryDbContext db, ITenantContext tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(tenant);
        if (string.IsNullOrWhiteSpace(tenant.TenantId) || !string.Equals(tenant.TenantId, TenantId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{Event} names tenant '{TenantId}' but arrived for tenant '{tenant.TenantId}'.");
        }

        var incoming = ProductCopy.Create(ProductId, Version, Sku, Name, IsActive);
        var inserted = await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO product_copies ("TenantId", "ProductId", "Sku", "NormalizedSku", "Name", "NormalizedName", "IsActive", "Version")
            VALUES ({TenantId}, {incoming.ProductId}, {incoming.Sku}, {incoming.NormalizedSku}, {incoming.Name}, {incoming.NormalizedName}, {incoming.IsActive}, {incoming.Version})
            ON CONFLICT ("TenantId", "ProductId") DO NOTHING
            """,
            cancellationToken);
        if (inserted == 1)
        {
            return;
        }

        var copy = await db.ProductCopies
            .FromSql($"""SELECT * FROM product_copies WHERE "TenantId" = {TenantId} AND "ProductId" = {ProductId} FOR UPDATE""")
            .SingleAsync(cancellationToken);
        copy.Apply(Version, Sku, Name, IsActive);
    }
}
