using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory.Api.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffListIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NormalizedEmail",
                table: "local_users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                collation: "C");

            migrationBuilder.Sql("UPDATE local_users SET \"NormalizedEmail\" = upper(btrim(\"Email\")) WHERE \"Email\" IS NOT NULL;");

            migrationBuilder.CreateIndex(
                name: "ix_role_assignments_role_users",
                table: "role_assignments",
                columns: new[] { "TenantId", "Role", "UserId" });

            migrationBuilder.CreateIndex(
                name: "ix_local_users_staff_list",
                table: "local_users",
                columns: new[] { "TenantId", "NormalizedEmail", "UserId" },
                filter: "\"UserType\" = 'staff' AND NOT \"IsDisabled\"")
                .Annotation("Npgsql:IndexInclude", new[] { "Email" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_role_assignments_role_users",
                table: "role_assignments");

            migrationBuilder.DropIndex(
                name: "ix_local_users_staff_list",
                table: "local_users");

            migrationBuilder.DropColumn(
                name: "NormalizedEmail",
                table: "local_users");
        }
    }
}
