using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportCourt.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class RestrictChatPhoneToTenDigits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ChatConversations_Contact",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChatConversations_Contact",
                schema: "dbo",
                table: "ChatConversations",
                sql: "([GuestName] IS NULL AND [GuestPhone] IS NULL) OR ([GuestName] IS NOT NULL AND [GuestPhone] IS NOT NULL AND LEN([GuestName]) >= 2 AND LEN([GuestPhone]) = 10 AND [GuestPhone] LIKE '0[35789]%' AND [GuestPhone] NOT LIKE '%[^0-9]%')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ChatConversations_Contact",
                schema: "dbo",
                table: "ChatConversations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChatConversations_Contact",
                schema: "dbo",
                table: "ChatConversations",
                sql: "([GuestName] IS NULL AND [GuestPhone] IS NULL) OR ([GuestName] IS NOT NULL AND [GuestPhone] IS NOT NULL AND LEN([GuestName]) >= 2 AND LEN([GuestPhone]) BETWEEN 10 AND 11 AND [GuestPhone] NOT LIKE '%[^0-9]%')");
        }
    }
}
