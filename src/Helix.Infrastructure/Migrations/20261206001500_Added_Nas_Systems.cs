using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Helix.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261206001500_Added_Nas_Systems : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "NasSystems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Vendor = table.Column<int>(type: "INTEGER", nullable: false),
                Host = table.Column<string>(type: "TEXT", maxLength: 253, nullable: false),
                Port = table.Column<int>(type: "INTEGER", nullable: false),
                UseHttps = table.Column<bool>(type: "INTEGER", nullable: false),
                Username = table.Column<string>(type: "TEXT", nullable: false),
                Password = table.Column<string>(type: "TEXT", nullable: false),
                CreatedOnUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                ModifiedOnUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NasSystems", x => x.Id);
                table.ForeignKey(
                    name: "FK_NasSystems_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_NasSystems_UserId",
            table: "NasSystems",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "NasSystems");
    }
}
