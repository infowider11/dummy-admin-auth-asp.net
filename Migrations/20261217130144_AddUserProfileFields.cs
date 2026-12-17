using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AdminAuthAsp.Migrations;

/// <inheritdoc />
public partial class _20261217130144_AddUserProfileFields : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ContactNumber",
            table: "Users",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProfileImagePath",
            table: "Users",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ContactNumber",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "ProfileImagePath",
            table: "Users");
    }
}
