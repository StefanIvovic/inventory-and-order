using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Order.Api.Persistence.Migrations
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
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, collation: "C"),
                    IsDisabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_local_users", x => new { x.TenantId, x.UserId });
                    table.CheckConstraint("ck_local_users_user_type", "\"UserType\" IN ('staff', 'customer')");
                });

            migrationBuilder.CreateTable(
                name: "role_assignments",
                columns: table => new
                {
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_assignments", x => new { x.TenantId, x.UserId, x.Role });
                    table.CheckConstraint("ck_role_assignments_role", "\"Role\" IN ('order.manager', 'order.viewer')");
                    table.ForeignKey(
                        name: "FK_role_assignments_local_users_TenantId_UserId",
                        columns: x => new { x.TenantId, x.UserId },
                        principalTable: "local_users",
                        principalColumns: new[] { "TenantId", "UserId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_local_users_staff_list",
                table: "local_users",
                columns: new[] { "TenantId", "NormalizedEmail", "UserId" },
                filter: "\"UserType\" = 'staff' AND NOT \"IsDisabled\"")
                .Annotation("Npgsql:IndexInclude", new[] { "Email" });

            migrationBuilder.CreateIndex(
                name: "IX_local_users_TenantId",
                table: "local_users",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "ix_role_assignments_role_users",
                table: "role_assignments",
                columns: new[] { "TenantId", "Role", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_role_assignments_TenantId",
                table: "role_assignments",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "role_assignments");

            migrationBuilder.DropTable(
                name: "local_users");
        }
    }
}
