using BuildingBlocks.Core.Tenancy;
using BuildingBlocks.EntityFrameworkCore;
using BuildingBlocks.Lookups;
using Microsoft.EntityFrameworkCore;
using Order.Api.Authorization;

namespace Order.Api.Persistence;

public sealed class OrderDbContext(DbContextOptions<OrderDbContext> options, ITenantContext tenantContext)
    : TenantDbContext(options, tenantContext)
{
    public const string StaffListIndex = "ix_local_users_staff_list";
    public const string RoleUsersIndex = "ix_role_assignments_role_users";
    public const string ProductCopyCurrencyCheck = "ck_product_copies_currency";
    public const string CartCurrencyCheck = "ck_carts_currency";
    public const string CartLineCartForeignKey = "fk_cart_lines_cart";
    public const string CartLineQuantityCheck = "ck_cart_lines_quantity";
    public const string OrderNumberIndex = "ux_orders_number";
    public const string OrderIdempotencyKeyIndex = "ux_orders_idempotency_key";
    public const string OrderPlacedIndex = "ix_orders_placed";
    public const string OrderCustomerIndex = "ix_orders_customer";
    public const string OrderEmailIndex = "ix_orders_customer_email";
    public const string OrderStatusIndex = "ix_orders_status";
    public const string OrderStatusForeignKey = "fk_orders_status";
    public const string OrderCurrencyCheck = "ck_orders_currency";
    public const string OrderLineOrderForeignKey = "fk_order_lines_order";
    public const string OrderLineQuantityCheck = "ck_order_lines_quantity";

    private const string ByteOrderCollation = "C";

    public DbSet<LocalUser> LocalUsers => Set<LocalUser>();

    public DbSet<RoleAssignment> RoleAssignments => Set<RoleAssignment>();

    public DbSet<ProductCopy> ProductCopies => Set<ProductCopy>();

    public DbSet<Cart> Carts => Set<Cart>();

    public DbSet<CartLine> CartLines => Set<CartLine>();

    public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();

    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    public DbSet<OrderNumber> OrderNumbers => Set<OrderNumber>();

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
            var roles = string.Join(", ", OrderRoles.Tenant.Keys.Order(StringComparer.Ordinal).Select(name => $"'{name}'"));
            entity.ToTable("role_assignments", table => table.HasCheckConstraint("ck_role_assignments_role", $"\"Role\" IN ({roles})"));
            entity.HasKey(a => new { a.TenantId, a.UserId, a.Role });
            entity.Property(a => a.Role).IsRequired().HasMaxLength(RoleAssignment.RoleMaxLength);
            entity.Property(a => a.AssignedAt).IsRequired();
            entity.HasIndex(a => new { a.TenantId, a.Role, a.UserId }).HasDatabaseName(RoleUsersIndex);
        });

        modelBuilder.Entity<ProductCopy>(entity =>
        {
            entity.ToTable("product_copies", table => table.HasCheckConstraint(ProductCopyCurrencyCheck, "\"Currency\" ~ '^[A-Z]{3}$'"));
            entity.HasKey(p => new { p.TenantId, p.ProductId });
            entity.Property(p => p.Sku).HasMaxLength(ProductCopy.SkuMaxLength);
            entity.Property(p => p.Name).HasMaxLength(ProductCopy.NameMaxLength);
            entity.Property(p => p.Price).HasPrecision(19, 4);
            entity.Property(p => p.Currency).HasMaxLength(ProductCopy.CurrencyLength).IsFixedLength();
            entity.Property(p => p.IsActive).HasDefaultValue(false);
            entity.Property(p => p.Version).HasDefaultValue(0L);
            entity.Property(p => p.Available).HasDefaultValue(0L);
            entity.Property(p => p.StockVersion).HasDefaultValue(0L);
        });

        modelBuilder.Entity<Cart>(entity =>
        {
            entity.ToTable("carts", table => table.HasCheckConstraint(CartCurrencyCheck, "\"Currency\" ~ '^[A-Z]{3}$'"));
            entity.HasKey(c => new { c.TenantId, c.CustomerId });
            entity.Property(c => c.Currency).HasMaxLength(ProductCopy.CurrencyLength).IsFixedLength();
            entity.HasMany(c => c.Lines).WithOne().HasForeignKey(l => new { l.TenantId, l.CustomerId })
                .HasConstraintName(CartLineCartForeignKey).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(c => c.Lines).HasField("lines");
        });

        modelBuilder.Entity<CartLine>(entity =>
        {
            entity.ToTable("cart_lines", table => table.HasCheckConstraint(CartLineQuantityCheck, $"\"Quantity\" BETWEEN 1 AND {CartLine.MaxQuantity}"));
            entity.HasKey(l => new { l.TenantId, l.CustomerId, l.ProductId });
        });

        modelBuilder.Entity<CustomerOrder>(entity =>
        {
            entity.ToTable("orders", table => table.HasCheckConstraint(OrderCurrencyCheck, "\"Currency\" ~ '^[A-Z]{3}$'"));
            entity.HasKey(o => new { o.TenantId, o.Id });
            entity.Property(o => o.Id).ValueGeneratedNever();
            entity.Property(o => o.CustomerEmail).HasMaxLength(LocalUser.EmailMaxLength);
            entity.Property(o => o.NormalizedCustomerEmail).HasMaxLength(LocalUser.EmailMaxLength).UseCollation(ByteOrderCollation);
            entity.Property(o => o.Currency).HasMaxLength(ProductCopy.CurrencyLength).IsFixedLength();
            entity.Property(o => o.Total).HasPrecision(19, 4);
            entity.Ignore(o => o.Units);
            entity.Ignore(o => o.CanCancel);
            entity.HasIndex(o => new { o.TenantId, o.Number }).IsUnique().HasDatabaseName(OrderNumberIndex);
            entity.HasIndex(o => new { o.TenantId, o.IdempotencyKey }).IsUnique().HasDatabaseName(OrderIdempotencyKeyIndex);
            entity.HasIndex(o => new { o.TenantId, o.PlacedAt, o.Id }).IsDescending(false, true, true).HasDatabaseName(OrderPlacedIndex);
            entity.HasIndex(o => new { o.TenantId, o.CustomerId, o.PlacedAt, o.Id }).IsDescending(false, false, true, true).HasDatabaseName(OrderCustomerIndex);
            entity.HasIndex(o => new { o.TenantId, o.NormalizedCustomerEmail }).HasDatabaseName(OrderEmailIndex);
            entity.HasIndex(o => new { o.TenantId, o.StatusId, o.PlacedAt, o.Id }).IsDescending(false, false, true, true).HasDatabaseName(OrderStatusIndex);
            entity.HasOne<LookupValue>().WithMany().HasForeignKey(o => o.StatusId)
                .HasConstraintName(OrderStatusForeignKey).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(o => o.Lines).WithOne().HasForeignKey(l => new { l.TenantId, l.OrderId })
                .HasConstraintName(OrderLineOrderForeignKey).OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(o => o.Lines).HasField("lines");
        });

        modelBuilder.Entity<OrderLine>(entity =>
        {
            entity.ToTable("order_lines", table => table.HasCheckConstraint(OrderLineQuantityCheck, "\"Quantity\" > 0"));
            entity.HasKey(l => new { l.TenantId, l.OrderId, l.LineNumber });
            entity.Property(l => l.Sku).HasMaxLength(ProductCopy.SkuMaxLength);
            entity.Property(l => l.Name).HasMaxLength(ProductCopy.NameMaxLength);
            entity.Property(l => l.UnitPrice).HasPrecision(19, 4);
            entity.Property(l => l.LineTotal).HasPrecision(19, 4);
        });

        modelBuilder.Entity<OrderNumber>(entity =>
        {
            entity.ToTable("order_numbers");
            entity.HasKey(n => n.TenantId);
        });

        base.OnModelCreating(modelBuilder);
    }
}
