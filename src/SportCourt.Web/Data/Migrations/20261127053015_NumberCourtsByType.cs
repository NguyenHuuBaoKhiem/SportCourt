using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportCourt.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class NumberCourtsByType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Courts_SportId_CourtNumber",
                schema: "dbo",
                table: "Courts");

            migrationBuilder.Sql("""
                ;WITH numbered AS (
                    SELECT Id, ROW_NUMBER() OVER (PARTITION BY SportId, FootballTeamSize ORDER BY Id) AS Number
                    FROM dbo.Courts
                )
                UPDATE court SET CourtNumber = numbered.Number,
                    Name = N'Sân số ' + CONVERT(nvarchar(20), numbered.Number)
                FROM dbo.Courts AS court
                INNER JOIN numbered ON numbered.Id = court.Id;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Courts_SportId_FootballTeamSize_CourtNumber",
                schema: "dbo",
                table: "Courts",
                columns: new[] { "SportId", "FootballTeamSize", "CourtNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Courts_SportId_FootballTeamSize_CourtNumber",
                schema: "dbo",
                table: "Courts");

            migrationBuilder.Sql("""
                ;WITH numbered AS (
                    SELECT Id, ROW_NUMBER() OVER (PARTITION BY SportId ORDER BY Id) AS Number
                    FROM dbo.Courts
                )
                UPDATE court SET CourtNumber = numbered.Number,
                    Name = N'Sân số ' + CONVERT(nvarchar(20), numbered.Number)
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
    }
}
