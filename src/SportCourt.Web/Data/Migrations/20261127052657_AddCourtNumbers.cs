using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportCourt.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCourtNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Databases baselined from schema.sql do not have this EF-created index.
            migrationBuilder.Sql("DROP INDEX IF EXISTS [IX_Courts_SportId] ON [dbo].[Courts];");

            migrationBuilder.AddColumn<int>(
                name: "CourtNumber",
                schema: "dbo",
                table: "Courts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql("""
                ;WITH numbered AS (
                    SELECT Id, ROW_NUMBER() OVER (PARTITION BY SportId ORDER BY Id) AS Number
                    FROM dbo.Courts
                )
                UPDATE court SET CourtNumber = numbered.Number
                FROM dbo.Courts AS court
                INNER JOIN numbered ON numbered.Id = court.Id;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Courts_SportId_CourtNumber",
                schema: "dbo",
                table: "Courts",
                columns: new[] { "SportId", "CourtNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Courts_SportId_CourtNumber",
                schema: "dbo",
                table: "Courts");

            migrationBuilder.DropColumn(
                name: "CourtNumber",
                schema: "dbo",
                table: "Courts");

            migrationBuilder.CreateIndex(
                name: "IX_Courts_SportId",
                schema: "dbo",
                table: "Courts",
                column: "SportId");
        }
    }
}
