using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Labka.Migrations;

public partial class AddMaintenanceLogs : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "MaintenanceLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                MeterId = table.Column<Guid>(type: "TEXT", nullable: false),
                Action = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                ActNumber = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                Reason = table.Column<string>(type: "TEXT", maxLength: 250, nullable: false),
                PlannedDays = table.Column<int>(type: "INTEGER", nullable: true),
                Warning = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                PerformedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MaintenanceLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_MaintenanceLogs_Meters_MeterId",
                    column: x => x.MeterId,
                    principalTable: "Meters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_MaintenanceLogs_MeterId",
            table: "MaintenanceLogs",
            column: "MeterId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MaintenanceLogs");
    }
}
