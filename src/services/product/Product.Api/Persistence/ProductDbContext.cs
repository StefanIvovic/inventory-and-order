using BuildingBlocks.Core.Tenancy;
using BuildingBlocks.EntityFrameworkCore;
using BuildingBlocks.Lookups;
using Microsoft.EntityFrameworkCore;
using Product.Api.Authorization;

namespace Product.Api.Persistence;

public sealed class ProductDbContext(DbContextOptions<ProductDbContext> options, ITenantContext tenantContext)
    : TenantDbContext(options, tenantContext)
{
    public const string ProductSkuIndex = "ux_products_tenant_sku";
    public const string ProductStatusSkuIndex = "ix_products_tenant_status_sku";
    public const string ProductNameIndex = "ix_products_tenant_name";
    public const string ProductAvailableIndex = "ix_products_tenant_status_sku_available";
    public const string ProductCurrencyForeignKey = "fk_products_currency";
    public const string ProductStatusForeignKey = "fk_products_status";
    public const string TenantCurrencyKey = "pk_tenant_currencies";
    public const string SettingsCurrencyForeignKey = "fk_tenant_settings_default_currency";
    public const string StaffListIndex = "ix_local_users_staff_list";
    public const string RoleUsersIndex = "ix_role_assignments_role_users";

    private const string ByteOrderCollation = "C";
    private const string CurrencyCodeCheck = "~ '^[A-Z]{3}$'";

    public DbSet<LocalUser> LocalUsers => Set<LocalUser>();

    public DbSet<RoleAssignment> RoleAssignments => Set<RoleAssignment>();

    public DbSet<DefaultCurrency> DefaultCurrencies => Set<DefaultCurrency>();

    public DbSet<TenantCurrency> TenantCurrencies => Set<TenantCurrency>();

    public DbSet<TenantSettings> TenantSettings => Set<TenantSettings>();

    public DbSet<CatalogProduct> Products => Set<CatalogProduct>();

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
            var roles = string.Join(", ", ProductRoles.Tenant.Keys.Order(StringComparer.Ordinal).Select(name => $"'{name}'"));
            entity.ToTable("role_assignments", table => table.HasCheckConstraint("ck_role_assignments_role", $"\"Role\" IN ({roles})"));
            entity.HasKey(a => new { a.TenantId, a.UserId, a.Role });
            entity.Property(a => a.Role).IsRequired().HasMaxLength(RoleAssignment.RoleMaxLength);
            entity.HasIndex(a => new { a.TenantId, a.Role, a.UserId }).HasDatabaseName(RoleUsersIndex);
            entity.Property(a => a.AssignedAt).IsRequired();
        });

        modelBuilder.Entity<DefaultCurrency>(entity =>
        {
            entity.ToTable("default_currencies", table =>
            {
                table.HasCheckConstraint("ck_default_currencies_code", $"\"Code\" {CurrencyCodeCheck}");
                table.HasCheckConstraint("ck_default_currencies_minor_units", $"\"MinorUnits\" BETWEEN 0 AND {TenantCurrency.MaxMinorUnits}");
            });
            entity.HasKey(c => c.Code).HasName("pk_default_currencies");
            entity.Property(c => c.Code).HasMaxLength(TenantCurrency.CodeLength).IsFixedLength();
            entity.Property(c => c.Name).IsRequired().HasMaxLength(TenantCurrency.NameMaxLength);
        });

        modelBuilder.Entity<TenantCurrency>(entity =>
        {
            entity.ToTable("tenant_currencies", table =>
            {
                table.HasCheckConstraint("ck_tenant_currencies_code", $"\"Code\" {CurrencyCodeCheck}");
                table.HasCheckConstraint("ck_tenant_currencies_minor_units", $"\"MinorUnits\" BETWEEN 0 AND {TenantCurrency.MaxMinorUnits}");
            });
            entity.HasKey(c => new { c.TenantId, c.Code }).HasName(TenantCurrencyKey);
            entity.Property(c => c.Code).HasMaxLength(TenantCurrency.CodeLength).IsFixedLength();
            entity.Property(c => c.Name).IsRequired().HasMaxLength(TenantCurrency.NameMaxLength);
        });

        modelBuilder.Entity<TenantSettings>(entity =>
        {
            entity.ToTable("tenant_settings");
            entity.HasKey(s => s.TenantId);
            entity.Property(s => s.DefaultCurrency).IsRequired().HasMaxLength(TenantCurrency.CodeLength).IsFixedLength();
            entity.HasOne<TenantCurrency>().WithMany().HasForeignKey(s => new { s.TenantId, s.DefaultCurrency })
                .HasConstraintName(SettingsCurrencyForeignKey).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CatalogProduct>(entity =>
        {
            entity.ToTable("products", table => table.HasCheckConstraint("ck_products_price", "\"Price\" >= 0"));
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Sku).IsRequired().HasMaxLength(CatalogProduct.SkuMaxLength);
            entity.Property(p => p.NormalizedSku).IsRequired().HasMaxLength(CatalogProduct.SkuMaxLength).UseCollation(ByteOrderCollation);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(CatalogProduct.NameMaxLength);
            entity.Property(p => p.NormalizedName).IsRequired().HasMaxLength(CatalogProduct.NameMaxLength).UseCollation(ByteOrderCollation);
            entity.Property(p => p.Description).HasMaxLength(CatalogProduct.DescriptionMaxLength);
            entity.Property(p => p.Currency).IsRequired().HasMaxLength(TenantCurrency.CodeLength).IsFixedLength();
            entity.Property(p => p.Price).HasPrecision(19, 4);
            entity.Property(p => p.Version).HasDefaultValue(0L);
            entity.Property(p => p.Available).HasDefaultValue(0L);
            entity.Property(p => p.StockVersion).HasDefaultValue(0L);
            entity.Ignore(p => p.IsActive);
            entity.Ignore(p => p.Status);
            entity.HasIndex(p => new { p.TenantId, p.NormalizedSku }).IsUnique().HasDatabaseName(ProductSkuIndex);
            entity.HasIndex(p => new { p.TenantId, p.StatusId, p.NormalizedSku }).HasDatabaseName(ProductStatusSkuIndex);
            entity.HasIndex(p => new { p.TenantId, p.NormalizedName }).HasDatabaseName(ProductNameIndex);
            entity.HasIndex(p => new { p.TenantId, p.StatusId, p.NormalizedSku }, ProductAvailableIndex).HasFilter("\"Available\" > 0");
            entity.HasOne<TenantCurrency>().WithMany().HasForeignKey(p => new { p.TenantId, p.Currency })
                .HasConstraintName(ProductCurrencyForeignKey).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<LookupValue>().WithMany().HasForeignKey(p => p.StatusId)
                .HasConstraintName(ProductStatusForeignKey).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }
}
