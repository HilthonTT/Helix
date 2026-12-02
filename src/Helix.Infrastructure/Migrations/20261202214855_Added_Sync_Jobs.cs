using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Helix.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261202214855_Added_Sync_Jobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SyncJobs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                SourcePath = table.Column<string>(type: "TEXT", nullable: false),
                DestinationPath = table.Column<string>(type: "TEXT", nullable: false),
                Mode = table.Column<int>(type: "INTEGER", nullable: false),
                Comparison = table.Column<int>(type: "INTEGER", nullable: false),
                LastRunOnUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                LastRunCopied = table.Column<int>(type: "INTEGER", nullable: false),
                LastRunDeleted = table.Column<int>(type: "INTEGER", nullable: false),
                LastRunFailed = table.Column<int>(type: "INTEGER", nullable: false),
                CreatedOnUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                ModifiedOnUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SyncJobs", x => x.Id);
                table.ForeignKey(
                    name: "FK_SyncJobs_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SyncJobs_UserId",
            table: "SyncJobs",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SyncJobs");
    }
}
