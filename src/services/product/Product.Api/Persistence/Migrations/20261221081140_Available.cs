using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Product.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Available : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_products_tenant_status_sku_in_stock",
                table: "products");

            migrationBuilder.RenameColumn(
                name: "OnHand",
                table: "products",
                newName: "Available");

            migrationBuilder.CreateIndex(
                name: "ix_products_tenant_status_sku_available",
                table: "products",
                columns: new[] { "TenantId", "StatusId", "NormalizedSku" },
                filter: "\"Available\" > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_products_tenant_status_sku_available",
                table: "products");

            migrationBuilder.RenameColumn(
                name: "Available",
                table: "products",
                newName: "OnHand");

            migrationBuilder.CreateIndex(
                name: "ix_products_tenant_status_sku_in_stock",
                table: "products",
                columns: new[] { "TenantId", "StatusId", "NormalizedSku" },
                filter: "\"OnHand\" > 0");
        }
    }
}
