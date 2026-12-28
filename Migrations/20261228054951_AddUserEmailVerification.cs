using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AdminAuthAsp.Migrations;

/// <inheritdoc />
public partial class _20261228054951_AddUserEmailVerification : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "EmailVerificationToken",
            table: "Users",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "EmailVerificationTokenExpiry",
            table: "Users",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "EmailVerified",
            table: "Users",
            type: "bit",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "EmailVerificationToken",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "EmailVerificationTokenExpiry",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "EmailVerified",
            table: "Users");
    }
}
