using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportCourt.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChatGuestContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GuestName",
                schema: "dbo",
                table: "ChatConversations",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuestPhone",
                schema: "dbo",
                table: "ChatConversations",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ResolvedAt",
                schema: "dbo",
                table: "ChatConversations",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResolvedByStaffUserId",
                schema: "dbo",
                table: "ChatConversations",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChatConversations_GuestPhone",
                schema: "dbo",
                table: "ChatConversations",
                column: "GuestPhone");

            migrationBuilder.CreateIndex(
                name: "IX_ChatConversations_ResolvedByStaffUserId",
                schema: "dbo",
                table: "ChatConversations",
                column: "ResolvedByStaffUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChatConversations_Contact",
                schema: "dbo",
                table: "ChatConversations",
                sql: "([GuestName] IS NULL AND [GuestPhone] IS NULL) OR ([GuestName] IS NOT NULL AND [GuestPhone] IS NOT NULL AND LEN([GuestName]) >= 2 AND LEN([GuestPhone]) BETWEEN 10 AND 11 AND [GuestPhone] NOT LIKE '%[^0-9]%')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChatConversations_Resolution",
                schema: "dbo",
                table: "ChatConversations",
                sql: "([ResolvedAt] IS NULL AND [ResolvedByStaffUserId] IS NULL) OR ([ResolvedAt] IS NOT NULL AND [ResolvedByStaffUserId] IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_ChatConversations_StaffUsers_ResolvedByStaffUserId",
                schema: "dbo",
                table: "ChatConversations",
                column: "ResolvedByStaffUserId",
                principalSchema: "dbo",
                principalTable: "StaffUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChatConversations_StaffUsers_ResolvedByStaffUserId",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.DropIndex(
                name: "IX_ChatConversations_GuestPhone",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.DropIndex(
                name: "IX_ChatConversations_ResolvedByStaffUserId",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChatConversations_Contact",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChatConversations_Resolution",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.DropColumn(
                name: "GuestName",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.DropColumn(
                name: "GuestPhone",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.DropColumn(
                name: "ResolvedAt",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.DropColumn(
                name: "ResolvedByStaffUserId",
                schema: "dbo",
                table: "ChatConversations");
        }
    }
}
