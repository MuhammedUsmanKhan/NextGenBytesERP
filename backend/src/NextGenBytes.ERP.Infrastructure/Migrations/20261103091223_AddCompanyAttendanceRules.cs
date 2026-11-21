using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyAttendanceRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GraceLateMinutes",
                table: "ShiftRosterAssignments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GraceMode",
                table: "ShiftRosterAssignments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CompanyAttendanceRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GraceLateMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 10),
                    GraceMode = table.Column<int>(type: "int", nullable: false),
                    DuplicateScanWindowSeconds = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    MaxShiftHours = table.Column<int>(type: "int", nullable: false, defaultValue: 14),
                    OvertimeThresholdMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 15),
                    MorningCutoffTime = table.Column<TimeOnly>(type: "time", nullable: false, defaultValue: new TimeOnly(12, 0, 0)),
                    EveningCutoffTime = table.Column<TimeOnly>(type: "time", nullable: false, defaultValue: new TimeOnly(16, 0, 0)),
                    DeviceGapThresholdPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false, defaultValue: 50.0m),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyAttendanceRules", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "GraceLateMinutes",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropColumn(
                name: "GraceMode",
                table: "ShiftRosterAssignments");
        }
    }
}
