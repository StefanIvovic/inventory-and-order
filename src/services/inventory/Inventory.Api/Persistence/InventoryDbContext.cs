using BuildingBlocks.Core.Tenancy;
using BuildingBlocks.EntityFrameworkCore;
using BuildingBlocks.Lookups;
using Inventory.Api.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options, ITenantContext tenantContext)
    : TenantDbContext(options, tenantContext)
{
    public const string WarehouseCodeIndex = "ux_warehouses_tenant_code";
    public const string WarehouseNameIndex = "ix_warehouses_tenant_name";
    public const string WarehouseStatusForeignKey = "fk_warehouses_status";
    public const string ProductCopySkuIndex = "ux_product_copies_tenant_sku";
    public const string ProductCopyNameIndex = "ix_product_copies_tenant_name";
    public const string ProductStockOnHandCheck = "ck_product_stock_on_hand";
    public const string ProductStockReservedCheck = "ck_product_stock_reserved";
    public const string ReservationStatusForeignKey = "fk_reservations_status";
    public const string ReservationLineReservationForeignKey = "fk_reservation_lines_reservation";
    public const string ReservationLineQuantityCheck = "ck_reservation_lines_quantity";
    public const string StockLevelOnHandCheck = "ck_stock_levels_on_hand";
    public const string StockLevelWarehouseForeignKey = "fk_stock_levels_warehouse";
    public const string StockLevelSkuIndex = "ix_stock_levels_tenant_sku_warehouse";
    public const string StockLevelWarehouseIndex = "ix_stock_levels_tenant_warehouse_sku";
    public const string StockEntryOnHandAfterCheck = "ck_stock_entries_on_hand_after";
    public const string StockEntryKeyIndex = "ux_stock_entries_tenant_key";
    public const string StockEntryLevelForeignKey = "fk_stock_entries_level";
    public const string StockEntryKindForeignKey = "fk_stock_entries_kind";
    public const string StockEntryReasonForeignKey = "fk_stock_entries_reason";
    public const string StockEntryHistoryIndex = "ix_stock_entries_history";
    public const string StaffListIndex = "ix_local_users_staff_list";
    public const string RoleUsersIndex = "ix_role_assignments_role_users";

    private const string ByteOrderCollation = "C";

    public DbSet<LocalUser> LocalUsers => Set<LocalUser>();

    public DbSet<RoleAssignment> RoleAssignments => Set<RoleAssignment>();

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    public DbSet<ProductCopy> ProductCopies => Set<ProductCopy>();

    public DbSet<ProductStock> ProductStock => Set<ProductStock>();

    public DbSet<StockLevel> StockLevels => Set<StockLevel>();

    public DbSet<StockEntry> StockEntries => Set<StockEntry>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    public DbSet<ReservationLine> ReservationLines => Set<ReservationLine>();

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
            entity.Property(u => u.NormalizedEmail).HasMaxLength(LocalUser.EmailMaxLength).UseCollation(ByteOrderCollation);
            entity.HasIndex(u => new { u.TenantId, u.NormalizedEmail, u.UserId })
                .HasDatabaseName(StaffListIndex)
                .HasFilter($"\"UserType\" = '{LocalUser.Staff}' AND NOT \"IsDisabled\"")
                .IncludeProperties(u => new { u.Email });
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
            entity.HasIndex(a => new { a.TenantId, a.Role, a.UserId }).HasDatabaseName(RoleUsersIndex);
        });

        modelBuilder.Entity<Warehouse>(entity =>
        {
            entity.ToTable("warehouses");
            entity.HasKey(w => w.Id);
            entity.Property(w => w.Code).IsRequired().HasMaxLength(Warehouse.CodeMaxLength);
            entity.Property(w => w.NormalizedCode).IsRequired().HasMaxLength(Warehouse.CodeMaxLength).UseCollation(ByteOrderCollation);
            entity.Property(w => w.Name).IsRequired().HasMaxLength(Warehouse.NameMaxLength);
            entity.Property(w => w.NormalizedName).IsRequired().HasMaxLength(Warehouse.NameMaxLength).UseCollation(ByteOrderCollation);
            entity.Property(w => w.Address).IsRequired().HasMaxLength(Warehouse.AddressMaxLength);
            entity.HasIndex(w => new { w.TenantId, w.NormalizedCode }).IsUnique().HasDatabaseName(WarehouseCodeIndex);
            entity.HasIndex(w => new { w.TenantId, w.NormalizedName }).HasDatabaseName(WarehouseNameIndex);
            entity.HasOne<LookupValue>().WithMany().HasForeignKey(w => w.StatusId)
                .HasConstraintName(WarehouseStatusForeignKey).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductCopy>(entity =>
        {
            entity.ToTable("product_copies");
            entity.HasKey(p => new { p.TenantId, p.ProductId });
            entity.Property(p => p.Sku).IsRequired().HasMaxLength(ProductCopy.SkuMaxLength);
            entity.Property(p => p.NormalizedSku).IsRequired().HasMaxLength(ProductCopy.SkuMaxLength).UseCollation(ByteOrderCollation);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(ProductCopy.NameMaxLength);
            entity.Property(p => p.NormalizedName).IsRequired().HasMaxLength(ProductCopy.NameMaxLength).UseCollation(ByteOrderCollation);
            entity.HasIndex(p => new { p.TenantId, p.NormalizedSku }).IsUnique().HasDatabaseName(ProductCopySkuIndex);
            entity.HasIndex(p => new { p.TenantId, p.NormalizedName }).HasDatabaseName(ProductCopyNameIndex);
        });

        modelBuilder.Entity<ProductStock>(entity =>
        {
            entity.ToTable("product_stock", table =>
            {
                table.HasCheckConstraint(ProductStockOnHandCheck, "\"OnHand\" >= 0");
                table.HasCheckConstraint(ProductStockReservedCheck, "\"Reserved\" >= 0 AND \"Reserved\" <= \"OnHand\"");
            });
            entity.HasKey(s => new { s.TenantId, s.ProductId });
        });

        modelBuilder.Entity<StockLevel>(entity =>
        {
            entity.ToTable("stock_levels", table => table.HasCheckConstraint(StockLevelOnHandCheck, "\"OnHand\" >= 0"));
            entity.HasKey(l => new { l.TenantId, l.ProductId, l.WarehouseId });
            entity.Property(l => l.NormalizedSku).IsRequired().HasMaxLength(ProductCopy.SkuMaxLength).UseCollation(ByteOrderCollation);
            entity.Property(l => l.NormalizedWarehouseCode).IsRequired().HasMaxLength(Warehouse.CodeMaxLength).UseCollation(ByteOrderCollation);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(l => l.WarehouseId)
                .HasConstraintName(StockLevelWarehouseForeignKey).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(l => new { l.TenantId, l.NormalizedSku, l.NormalizedWarehouseCode }).HasDatabaseName(StockLevelSkuIndex);
            entity.HasIndex(l => new { l.TenantId, l.WarehouseId, l.NormalizedSku }).HasDatabaseName(StockLevelWarehouseIndex);
        });

        modelBuilder.Entity<StockEntry>(entity =>
        {
            entity.ToTable("stock_entries", table => table.HasCheckConstraint(StockEntryOnHandAfterCheck, "\"OnHandAfter\" >= 0"));
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Sequence).UseIdentityAlwaysColumn();
            entity.HasOne<StockLevel>().WithMany().HasForeignKey(e => new { e.TenantId, e.ProductId, e.WarehouseId })
                .HasConstraintName(StockEntryLevelForeignKey).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<LookupValue>().WithMany().HasForeignKey(e => e.KindId)
                .HasConstraintName(StockEntryKindForeignKey).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<LookupValue>().WithMany().HasForeignKey(e => e.ReasonId)
                .HasConstraintName(StockEntryReasonForeignKey).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => new { e.TenantId, e.IdempotencyKey }).IsUnique().HasDatabaseName(StockEntryKeyIndex);
            entity.HasIndex(e => new { e.TenantId, e.ProductId, e.WarehouseId, e.Sequence })
                .IsDescending(false, false, false, true).HasDatabaseName(StockEntryHistoryIndex);
        });

        modelBuilder.Entity<Reservation>(entity =>
        {
            entity.ToTable("reservations");
            entity.HasKey(r => new { r.TenantId, r.OrderId });
            entity.HasOne<LookupValue>().WithMany().HasForeignKey(r => r.StatusId)
                .HasConstraintName(ReservationStatusForeignKey).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(r => r.Lines).WithOne().HasForeignKey(l => new { l.TenantId, l.OrderId })
                .HasConstraintName(ReservationLineReservationForeignKey).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(r => r.Lines).HasField("lines");
        });

        modelBuilder.Entity<ReservationLine>(entity =>
        {
            entity.ToTable("reservation_lines", table => table.HasCheckConstraint(ReservationLineQuantityCheck, "\"Quantity\" > 0"));
            entity.HasKey(l => new { l.TenantId, l.OrderId, l.ProductId });
        });

        base.OnModelCreating(modelBuilder);
    }
}
