using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Labka.Migrations;

public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Meters",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                SerialNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Type = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Location = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                InstalledAt = table.Column<long>(type: "INTEGER", nullable: false),
                Coefficient = table.Column<string>(type: "TEXT", nullable: false),
                Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Meters", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "MeterReadings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                MeterId = table.Column<Guid>(type: "TEXT", nullable: false),
                RecordedAt = table.Column<long>(type: "INTEGER", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MeterReadings", x => x.Id);
                table.ForeignKey(
                    name: "FK_MeterReadings_Meters_MeterId",
                    column: x => x.MeterId,
                    principalTable: "Meters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "Meters",
            columns: new[] { "Id", "Coefficient", "InstalledAt", "Location", "Notes", "SerialNumber", "Status", "Type" },
            values: new object[]
            {
                new Guid("11111111-1111-4111-8111-111111111111"),
                "1.0",
                639028224000000000L,
                "вул. Шевченка, 10, кв. 1",
                "Базовий лічильник вводу №1",
                "EL-2026-001",
                "Active",
                "Електроенергія"
            });

        migrationBuilder.CreateIndex(
            name: "IX_MeterReadings_MeterId_RecordedAt",
            table: "MeterReadings",
            columns: new[] { "MeterId", "RecordedAt" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "MeterReadings");

        migrationBuilder.DropTable(
            name: "Meters");
    }
}
