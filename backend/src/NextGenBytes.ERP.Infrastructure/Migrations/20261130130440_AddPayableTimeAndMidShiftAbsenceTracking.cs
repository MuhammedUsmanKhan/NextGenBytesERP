using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPayableTimeAndMidShiftAbsenceTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeOnly>(
                name: "BreakEnd",
                table: "ShiftRosterAssignments",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "BreakStart",
                table: "ShiftRosterAssignments",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsBreakPaid",
                table: "ShiftRosterAssignments",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "BreakEnd",
                table: "ShiftDefinitions",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "BreakStart",
                table: "ShiftDefinitions",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsBreakPaid",
                table: "ShiftDefinitions",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnauthorizedAbsenceDeduction",
                table: "Payslips",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "UnauthorizedAbsenceMinutes",
                table: "Payslips",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AuthorizedPaidAbsenceMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "HasManualTimelineOverride",
                table: "DailyAttendances",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MidShiftIntervalsJson",
                table: "DailyAttendances",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "PaidBreakMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PayableMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PunchTimelineJson",
                table: "DailyAttendances",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "UnauthorizedAbsenceMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "DefaultBreakEnd",
                table: "CompanyAttendanceRules",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "DefaultBreakStart",
                table: "CompanyAttendanceRules",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultIsBreakPaid",
                table: "CompanyAttendanceRules",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "EarlyLeavePolicy",
                table: "CompanyAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "LivePollCurrentMonthOnly",
                table: "CompanyAttendanceRules",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "LivePollLookbackDays",
                table: "CompanyAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<int>(
                name: "MidShiftAbsencePolicy",
                table: "CompanyAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "MinWorkSessionMinutes",
                table: "CompanyAttendanceRules",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "AuthorizedPaidAbsenceMinutes",
                table: "AttendanceSummaries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TotalPayableMinutes",
                table: "AttendanceSummaries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "UnauthorizedAbsenceMinutes",
                table: "AttendanceSummaries",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BreakEnd",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropColumn(
                name: "BreakStart",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropColumn(
                name: "IsBreakPaid",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropColumn(
                name: "BreakEnd",
                table: "ShiftDefinitions");

            migrationBuilder.DropColumn(
                name: "BreakStart",
                table: "ShiftDefinitions");

            migrationBuilder.DropColumn(
                name: "IsBreakPaid",
                table: "ShiftDefinitions");

            migrationBuilder.DropColumn(
                name: "UnauthorizedAbsenceDeduction",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "UnauthorizedAbsenceMinutes",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "AuthorizedPaidAbsenceMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "HasManualTimelineOverride",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "MidShiftIntervalsJson",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "PaidBreakMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "PayableMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "PunchTimelineJson",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "UnauthorizedAbsenceMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "DefaultBreakEnd",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "DefaultBreakStart",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "DefaultIsBreakPaid",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "EarlyLeavePolicy",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "LivePollCurrentMonthOnly",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "LivePollLookbackDays",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "MidShiftAbsencePolicy",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "MinWorkSessionMinutes",
                table: "CompanyAttendanceRules");

            migrationBuilder.DropColumn(
                name: "AuthorizedPaidAbsenceMinutes",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "TotalPayableMinutes",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "UnauthorizedAbsenceMinutes",
                table: "AttendanceSummaries");
        }
    }
}
