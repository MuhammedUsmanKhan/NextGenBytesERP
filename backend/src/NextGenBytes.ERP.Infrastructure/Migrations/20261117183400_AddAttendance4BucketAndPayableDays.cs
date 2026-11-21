using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendance4BucketAndPayableDays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "HolidayDays",
                table: "Payslips",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalPayableDays",
                table: "Payslips",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "WeeklyOffDays",
                table: "Payslips",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "HolidayDays",
                table: "AttendanceSummaries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TotalCalendarDays",
                table: "AttendanceSummaries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalPayableDays",
                table: "AttendanceSummaries",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "WeeklyOffDays",
                table: "AttendanceSummaries",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HolidayDays",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "TotalPayableDays",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "WeeklyOffDays",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "HolidayDays",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "TotalCalendarDays",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "TotalPayableDays",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "WeeklyOffDays",
                table: "AttendanceSummaries");
        }
    }
}
