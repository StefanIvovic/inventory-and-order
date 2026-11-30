using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Product.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Catalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "default_currencies",
                columns: table => new
                {
                    Code = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MinorUnits = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_default_currencies", x => x.Code);
                    table.CheckConstraint("ck_default_currencies_code", "\"Code\" ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_default_currencies_minor_units", "\"MinorUnits\" BETWEEN 0 AND 4");
                });

            migrationBuilder.CreateTable(
                name: "lookup_types",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lookup_types", x => x.Id);
                    table.CheckConstraint("ck_lookup_types_code", "\"Code\" ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
                });

            migrationBuilder.CreateTable(
                name: "tenant_currencies",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MinorUnits = table.Column<short>(type: "smallint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenant_currencies", x => new { x.TenantId, x.Code });
                    table.CheckConstraint("ck_tenant_currencies_code", "\"Code\" ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_tenant_currencies_minor_units", "\"MinorUnits\" BETWEEN 0 AND 4");
                });

            migrationBuilder.CreateTable(
                name: "lookup_values",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LookupTypeId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lookup_values", x => x.Id);
                    table.CheckConstraint("ck_lookup_values_code", "\"Code\" ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
                    table.ForeignKey(
                        name: "FK_lookup_values_lookup_types_LookupTypeId",
                        column: x => x.LookupTypeId,
                        principalTable: "lookup_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tenant_settings",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DefaultCurrency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_settings", x => x.TenantId);
                    table.ForeignKey(
                        name: "fk_tenant_settings_default_currency",
                        columns: x => new { x.TenantId, x.DefaultCurrency },
                        principalTable: "tenant_currencies",
                        principalColumns: new[] { "TenantId", "Code" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "products",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NormalizedSku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "C"),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "C"),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    StatusId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_products", x => x.Id);
                    table.CheckConstraint("ck_products_price", "\"Price\" >= 0");
                    table.ForeignKey(
                        name: "fk_products_currency",
                        columns: x => new { x.TenantId, x.Currency },
                        principalTable: "tenant_currencies",
                        principalColumns: new[] { "TenantId", "Code" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_products_status",
                        column: x => x.StatusId,
                        principalTable: "lookup_values",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_lookup_types_code",
                table: "lookup_types",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lookup_values_type_name",
                table: "lookup_values",
                columns: new[] { "LookupTypeId", "Name", "Id" });

            migrationBuilder.CreateIndex(
                name: "ux_lookup_values_type_code",
                table: "lookup_values",
                columns: new[] { "LookupTypeId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_products_StatusId",
                table: "products",
                column: "StatusId");

            migrationBuilder.CreateIndex(
                name: "ix_products_tenant_name",
                table: "products",
                columns: new[] { "TenantId", "NormalizedName" });

            migrationBuilder.CreateIndex(
                name: "ix_products_tenant_status_sku",
                table: "products",
                columns: new[] { "TenantId", "StatusId", "NormalizedSku" });

            migrationBuilder.CreateIndex(
                name: "IX_products_TenantId",
                table: "products",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_products_TenantId_Currency",
                table: "products",
                columns: new[] { "TenantId", "Currency" });

            migrationBuilder.CreateIndex(
                name: "ux_products_tenant_sku",
                table: "products",
                columns: new[] { "TenantId", "NormalizedSku" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tenant_currencies_TenantId",
                table: "tenant_currencies",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_settings_TenantId",
                table: "tenant_settings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_tenant_settings_TenantId_DefaultCurrency",
                table: "tenant_settings",
                columns: new[] { "TenantId", "DefaultCurrency" });

            migrationBuilder.Sql("""
                INSERT INTO default_currencies ("Code", "Name", "MinorUnits") VALUES ('EUR', 'Euro', 2), ('USD', 'United States dollar', 2);
                INSERT INTO tenant_currencies ("TenantId", "Code", "Name", "MinorUnits", "CreatedAt")
                SELECT tenants."TenantId", d."Code", d."Name", d."MinorUnits", now()
                FROM (SELECT DISTINCT "TenantId" FROM local_users) tenants CROSS JOIN default_currencies d
                ON CONFLICT DO NOTHING;
                INSERT INTO tenant_settings ("TenantId", "DefaultCurrency")
                SELECT DISTINCT "TenantId", 'EUR' FROM local_users
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "default_currencies");

            migrationBuilder.DropTable(
                name: "products");

            migrationBuilder.DropTable(
                name: "tenant_settings");

            migrationBuilder.DropTable(
                name: "lookup_values");

            migrationBuilder.DropTable(
                name: "tenant_currencies");

            migrationBuilder.DropTable(
                name: "lookup_types");
        }
    }
}
