using BuildingBlocks.Core.Tenancy;
using BuildingBlocks.EntityFrameworkCore;
using BuildingBlocks.Lookups;
using Inventory.Api.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options, ITenantContext tenantContext)
    : TenantDbContext(options, tenantContext)
{
    public DbSet<LocalUser> LocalUsers => Set<LocalUser>();

    public DbSet<RoleAssignment> RoleAssignments => Set<RoleAssignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyLookups();

        modelBuilder.Entity<LocalUser>(entity =>
        {
            var types = string.Join(", ", LocalUser.UserTypes.Select(type => $"'{type}'"));
            entity.ToTable("local_users", table => table.HasCheckConstraint("ck_local_users_user_type", $"\"UserType\" IN ({types})"));
            entity.HasKey(u => new { u.TenantId, u.UserId });
            entity.Property(u => u.UserType).HasMaxLength(LocalUser.UserTypeMaxLength);
            entity.Property(u => u.Email).HasMaxLength(LocalUser.EmailMaxLength);
            entity.Property(u => u.IsDisabled).IsRequired();
            entity.Ignore(u => u.IsActiveStaff);
        });

        modelBuilder.Entity<RoleAssignment>(entity =>
        {
            entity.HasOne<LocalUser>().WithMany().HasForeignKey(a => new { a.TenantId, a.UserId }).OnDelete(DeleteBehavior.Restrict);
            var roles = string.Join(", ", InventoryRoles.Tenant.Keys.Order(StringComparer.Ordinal).Select(name => $"'{name}'"));
            entity.ToTable("role_assignments", table => table.HasCheckConstraint("ck_role_assignments_role", $"\"Role\" IN ({roles})"));
            entity.HasKey(a => new { a.TenantId, a.UserId, a.Role });
            entity.Property(a => a.Role).IsRequired().HasMaxLength(RoleAssignment.RoleMaxLength);
            entity.Property(a => a.AssignedAt).IsRequired();
        });

        base.OnModelCreating(modelBuilder);
    }
}
