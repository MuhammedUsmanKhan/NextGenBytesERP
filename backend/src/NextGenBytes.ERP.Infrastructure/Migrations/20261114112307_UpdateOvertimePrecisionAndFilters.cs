using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpdateOvertimePrecisionAndFilters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CountRosterShiftAsPreAuthorized",
                table: "OvertimePolicies",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "DailyOvertimeCapMinutes",
                table: "OvertimePolicies",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DailyOvertimeThresholdMinutes",
                table: "OvertimePolicies",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DefaultCompensationType",
                table: "OvertimePolicies",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "HolidayMultiplier",
                table: "OvertimePolicies",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "MinimumOvertimeMinutes",
                table: "OvertimePolicies",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MonthlyOvertimeCapMinutes",
                table: "OvertimePolicies",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "NormalMultiplier",
                table: "OvertimePolicies",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "OvertimeMode",
                table: "OvertimePolicies",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "RequireSupervisorApproval",
                table: "OvertimePolicies",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "SpecialMultiplier",
                table: "OvertimePolicies",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "WeekendMultiplier",
                table: "OvertimePolicies",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "MonthlyOvertimeAdjustments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "WorkDate",
                table: "MonthlyOvertimeAdjustments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "EmployeeOvertimePolicies",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CountRosterShiftAsPreAuthorized",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "DailyOvertimeCapMinutes",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "DailyOvertimeThresholdMinutes",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "DefaultCompensationType",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "HolidayMultiplier",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "MinimumOvertimeMinutes",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "MonthlyOvertimeCapMinutes",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "NormalMultiplier",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "OvertimeMode",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "RequireSupervisorApproval",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "SpecialMultiplier",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "WeekendMultiplier",
                table: "OvertimePolicies");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "MonthlyOvertimeAdjustments");

            migrationBuilder.DropColumn(
                name: "WorkDate",
                table: "MonthlyOvertimeAdjustments");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "EmployeeOvertimePolicies");
        }
    }
}
