using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AdminAuthAsp.Migrations;

/// <inheritdoc />
public partial class _20261224094249_AddProductQrCode : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "QrCodePath",
            table: "Products",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "QrCodePath",
            table: "Products");
    }
}
