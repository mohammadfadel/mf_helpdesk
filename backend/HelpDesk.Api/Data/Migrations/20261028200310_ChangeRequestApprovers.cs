using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HelpDesk.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ChangeRequestApprovers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ChangeApprovedAt",
                table: "Tickets",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ChangeApprovedById",
                table: "Tickets",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrganizationChangeApprovers",
                columns: table => new
                {
                    OrganizationId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationChangeApprovers", x => new { x.OrganizationId, x.UserId });
                    table.ForeignKey(
                        name: "FK_OrganizationChangeApprovers_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrganizationChangeApprovers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_ChangeApprovedById",
                table: "Tickets",
                column: "ChangeApprovedById");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationChangeApprovers_UserId",
                table: "OrganizationChangeApprovers",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_Users_ChangeApprovedById",
                table: "Tickets",
                column: "ChangeApprovedById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                UPDATE Tickets
                SET ChangeApprovedAt = CreatedAt
                WHERE Type = 3 AND ChangeApprovedAt IS NULL
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_Users_ChangeApprovedById",
                table: "Tickets");

            migrationBuilder.DropTable(
                name: "OrganizationChangeApprovers");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_ChangeApprovedById",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "ChangeApprovedAt",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "ChangeApprovedById",
                table: "Tickets");
        }
    }
}
