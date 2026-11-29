using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Product.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LocalUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "local_users",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    IsDisabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_local_users", x => new { x.TenantId, x.UserId });
                    table.CheckConstraint("ck_local_users_user_type", "\"UserType\" IN ('staff', 'customer')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_local_users_TenantId",
                table: "local_users",
                column: "TenantId");

            migrationBuilder.AddForeignKey(
                name: "FK_role_assignments_local_users_TenantId_UserId",
                table: "role_assignments",
                columns: new[] { "TenantId", "UserId" },
                principalTable: "local_users",
                principalColumns: new[] { "TenantId", "UserId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_role_assignments_local_users_TenantId_UserId",
                table: "role_assignments");

            migrationBuilder.DropTable(
                name: "local_users");
        }
    }
}
