using BuildingBlocks.Core.Tenancy;
using BuildingBlocks.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Order.Api.Persistence;

public sealed class OrderDbContext(DbContextOptions<OrderDbContext> options, ITenantContext tenantContext)
    : TenantDbContext(options, tenantContext);
