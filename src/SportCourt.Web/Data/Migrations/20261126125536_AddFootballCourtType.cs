using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportCourt.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFootballCourtType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FootballTeamSize",
                schema: "dbo",
                table: "Courts",
                type: "int",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Courts_FootballTeamSize",
                schema: "dbo",
                table: "Courts",
                sql: "[FootballTeamSize] IS NULL OR [FootballTeamSize] IN (5, 7, 11)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Courts_FootballTeamSize",
                schema: "dbo",
                table: "Courts");

            migrationBuilder.DropColumn(
                name: "FootballTeamSize",
                schema: "dbo",
                table: "Courts");
        }
    }
}
