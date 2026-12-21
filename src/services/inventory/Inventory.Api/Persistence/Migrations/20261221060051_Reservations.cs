using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Reservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Reserved",
                table: "product_stock",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "reservations",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    StatusId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservations", x => new { x.TenantId, x.OrderId });
                    table.ForeignKey(
                        name: "fk_reservations_status",
                        column: x => x.StatusId,
                        principalTable: "lookup_values",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reservation_lines",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservation_lines", x => new { x.TenantId, x.OrderId, x.ProductId });
                    table.CheckConstraint("ck_reservation_lines_quantity", "\"Quantity\" > 0");
                    table.ForeignKey(
                        name: "fk_reservation_lines_reservation",
                        columns: x => new { x.TenantId, x.OrderId },
                        principalTable: "reservations",
                        principalColumns: new[] { "TenantId", "OrderId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_product_stock_reserved",
                table: "product_stock",
                sql: "\"Reserved\" >= 0 AND \"Reserved\" <= \"OnHand\"");

            migrationBuilder.CreateIndex(
                name: "IX_reservation_lines_TenantId",
                table: "reservation_lines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_reservations_StatusId",
                table: "reservations",
                column: "StatusId");

            migrationBuilder.CreateIndex(
                name: "IX_reservations_TenantId",
                table: "reservations",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reservation_lines");

            migrationBuilder.DropTable(
                name: "reservations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_product_stock_reserved",
                table: "product_stock");

            migrationBuilder.DropColumn(
                name: "Reserved",
                table: "product_stock");
        }
    }
}
