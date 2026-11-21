using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddShiftDynamicPunchWindows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EarlyArrivalMarginMinutes",
                table: "ShiftRosterAssignments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EarlyDepartureMarginMinutes",
                table: "ShiftRosterAssignments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LateArrivalMarginMinutes",
                table: "ShiftRosterAssignments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxOvertimeMarginMinutes",
                table: "ShiftRosterAssignments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EarlyArrivalMarginMinutes",
                table: "ShiftDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 120);

            migrationBuilder.AddColumn<int>(
                name: "EarlyDepartureMarginMinutes",
                table: "ShiftDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 120);

            migrationBuilder.AddColumn<int>(
                name: "LateArrivalMarginMinutes",
                table: "ShiftDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 120);

            migrationBuilder.AddColumn<int>(
                name: "MaxOvertimeMarginMinutes",
                table: "ShiftDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 360);

            migrationBuilder.AddColumn<int>(
                name: "DefaultEarlyArrivalMarginMinutes",
                table: "CompanyAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 120);

            migrationBuilder.AddColumn<int>(
                name: "DefaultEarlyDepartureMarginMinutes",
                table: "CompanyAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 120);

            migrationBuilder.AddColumn<int>(
                name: "DefaultLateArrivalMarginMinutes",
                table: "CompanyAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 120);

            migrationBuilder.AddColumn<int>(
                name: "DefaultMaxOvertimeMarginMinutes",
                table: "CompanyAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 360);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EarlyArrivalMarginMinutes",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropColumn(
                name: "EarlyDepartureMarginMinutes",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropColumn(
                name: "LateArrivalMarginMinutes",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropColumn(
                name: "MaxOvertimeMarginMinutes",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropColumn(
                name: "EarlyArrivalMarginMinutes",
                table: "ShiftDefinitions");

            migrationBuilder.DropColumn(
                name: "EarlyDepartureMarginMinutes",
                table: "ShiftDefinitions");

            migrationBuilder.DropColumn(
                name: "LateArrivalMarginMinutes",
                table: "ShiftDefinitions");

            migrationBuilder.DropColumn(
                name: "MaxOvertimeMarginMinutes",
                table: "ShiftDefinitions");

            migrationBuilder.DropColumn(
                name: "DefaultEarlyArrivalMarginMinutes",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "DefaultEarlyDepartureMarginMinutes",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "DefaultLateArrivalMarginMinutes",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "DefaultMaxOvertimeMarginMinutes",
                table: "CompanyAttendanceRules");
        }
    }
}
