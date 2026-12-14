using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Helix.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214173427_Added_Schedule_Sync_Jobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "SyncJobId",
            table: "Schedules",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Schedules_SyncJobId",
            table: "Schedules",
            column: "SyncJobId");

        migrationBuilder.AddForeignKey(
            name: "FK_Schedules_SyncJobs_SyncJobId",
            table: "Schedules",
            column: "SyncJobId",
            principalTable: "SyncJobs",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Schedules_SyncJobs_SyncJobId",
            table: "Schedules");

        migrationBuilder.DropIndex(
            name: "IX_Schedules_SyncJobId",
            table: "Schedules");

        migrationBuilder.DropColumn(
            name: "SyncJobId",
            table: "Schedules");
    }
}
