using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AdminAuthAsp.Migrations;

/// <inheritdoc />
public partial class _20261231055217_AddQuotationTables : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Quotations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                QuotationCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CreatedBy = table.Column<int>(type: "int", nullable: false),
                UserId = table.Column<int>(type: "int", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Quotations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Quotations_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "QuotationProducts",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                QuotationId = table.Column<int>(type: "int", nullable: false),
                ProductId = table.Column<int>(type: "int", nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                Price = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuotationProducts", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuotationProducts_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_QuotationProducts_Quotations_QuotationId",
                    column: x => x.QuotationId,
                    principalTable: "Quotations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "QuotationStatuses",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                QuotationId = table.Column<int>(type: "int", nullable: false),
                Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CreatedBy = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuotationStatuses", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuotationStatuses_Quotations_QuotationId",
                    column: x => x.QuotationId,
                    principalTable: "Quotations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_QuotationProducts_ProductId",
            table: "QuotationProducts",
            column: "ProductId");

        migrationBuilder.CreateIndex(
            name: "IX_QuotationProducts_QuotationId",
            table: "QuotationProducts",
            column: "QuotationId");

        migrationBuilder.CreateIndex(
            name: "IX_Quotations_UserId",
            table: "Quotations",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_QuotationStatuses_QuotationId",
            table: "QuotationStatuses",
            column: "QuotationId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "QuotationProducts");

        migrationBuilder.DropTable(
            name: "QuotationStatuses");

        migrationBuilder.DropTable(
            name: "Quotations");
    }
}
