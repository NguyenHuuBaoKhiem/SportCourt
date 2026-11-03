using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportCourt.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVnpayDeposit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DECLARE @constraintName sysname;
SELECT TOP (1) @constraintName = cc.name
FROM sys.check_constraints cc
JOIN sys.tables t ON cc.parent_object_id = t.object_id
JOIN sys.schemas sc ON t.schema_id = sc.schema_id
WHERE sc.name = 'dbo' AND t.name = 'Payments' AND cc.definition LIKE '%Method%';
IF @constraintName IS NOT NULL
BEGIN
    DECLARE @dropSql nvarchar(max) = N'ALTER TABLE dbo.Payments DROP CONSTRAINT ' + QUOTENAME(@constraintName);
    EXEC sp_executesql @dropSql;
END
ALTER TABLE dbo.Payments ADD CONSTRAINT CK_Payments_Method
    CHECK (Method IN ('cash', 'transfer', 'vnpay'));
");

            migrationBuilder.CreateTable(
                name: "VnpayPaymentAttempts",
                schema: "dbo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BookingId = table.Column<int>(type: "int", nullable: false),
                    PaymentId = table.Column<int>(type: "int", nullable: true),
                    TxnRef = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    GatewayTransactionNo = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    ResponseCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(0)", precision: 0, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset(0)", precision: 0, nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VnpayPaymentAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VnpayPaymentAttempts_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "dbo",
                        principalTable: "Bookings",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VnpayPaymentAttempts_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "dbo",
                        principalTable: "Payments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_VnpayPaymentAttempts_BookingId",
                schema: "dbo",
                table: "VnpayPaymentAttempts",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_VnpayPaymentAttempts_PaymentId",
                schema: "dbo",
                table: "VnpayPaymentAttempts",
                column: "PaymentId",
                unique: true,
                filter: "[PaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VnpayPaymentAttempts_TxnRef",
                schema: "dbo",
                table: "VnpayPaymentAttempts",
                column: "TxnRef",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VnpayPaymentAttempts",
                schema: "dbo");
        }
    }
}


