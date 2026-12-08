using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Product.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "OnHand",
                table: "products",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "StockVersion",
                table: "products",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateIndex(
                name: "ix_products_tenant_status_sku_in_stock",
                table: "products",
                columns: new[] { "TenantId", "StatusId", "NormalizedSku" },
                filter: "\"OnHand\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_products_tenant_status_sku_in_stock",
                table: "products");

            migrationBuilder.DropColumn(
                name: "OnHand",
                table: "products");

            migrationBuilder.DropColumn(
                name: "StockVersion",
                table: "products");
        }
    }
}
