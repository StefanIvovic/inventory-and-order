using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Inventory.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Ledger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "product_stock",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    OnHand = table.Column<long>(type: "bigint", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_product_stock", x => new { x.TenantId, x.ProductId });
                    table.CheckConstraint("ck_product_stock_on_hand", "\"OnHand\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "stock_levels",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    NormalizedSku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "C"),
                    NormalizedWarehouseCode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, collation: "C"),
                    OnHand = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_levels", x => new { x.TenantId, x.ProductId, x.WarehouseId });
                    table.CheckConstraint("ck_stock_levels_on_hand", "\"OnHand\" >= 0");
                    table.ForeignKey(
                        name: "fk_stock_levels_warehouse",
                        column: x => x.WarehouseId,
                        principalTable: "warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    KindId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    ReasonId = table.Column<Guid>(type: "uuid", nullable: true),
                    OnHandAfter = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_entries", x => x.Id);
                    table.CheckConstraint("ck_stock_entries_on_hand_after", "\"OnHandAfter\" >= 0");
                    table.ForeignKey(
                        name: "fk_stock_entries_kind",
                        column: x => x.KindId,
                        principalTable: "lookup_values",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_entries_level",
                        columns: x => new { x.TenantId, x.ProductId, x.WarehouseId },
                        principalTable: "stock_levels",
                        principalColumns: new[] { "TenantId", "ProductId", "WarehouseId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_entries_reason",
                        column: x => x.ReasonId,
                        principalTable: "lookup_values",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_product_stock_TenantId",
                table: "product_stock",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "ix_stock_entries_history",
                table: "stock_entries",
                columns: new[] { "TenantId", "ProductId", "WarehouseId", "Sequence" },
                descending: new[] { false, false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_stock_entries_KindId",
                table: "stock_entries",
                column: "KindId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_entries_ReasonId",
                table: "stock_entries",
                column: "ReasonId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_entries_TenantId",
                table: "stock_entries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "ux_stock_entries_tenant_key",
                table: "stock_entries",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_levels_tenant_sku_warehouse",
                table: "stock_levels",
                columns: new[] { "TenantId", "NormalizedSku", "NormalizedWarehouseCode" });

            migrationBuilder.CreateIndex(
                name: "ix_stock_levels_tenant_warehouse_sku",
                table: "stock_levels",
                columns: new[] { "TenantId", "WarehouseId", "NormalizedSku" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_levels_TenantId",
                table: "stock_levels",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_levels_WarehouseId",
                table: "stock_levels",
                column: "WarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "product_stock");

            migrationBuilder.DropTable(
                name: "stock_entries");

            migrationBuilder.DropTable(
                name: "stock_levels");
        }
    }
}
