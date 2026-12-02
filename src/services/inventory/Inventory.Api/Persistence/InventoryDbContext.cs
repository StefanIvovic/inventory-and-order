using BuildingBlocks.Core.Tenancy;
using BuildingBlocks.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options, ITenantContext tenantContext)
    : TenantDbContext(options, tenantContext);
