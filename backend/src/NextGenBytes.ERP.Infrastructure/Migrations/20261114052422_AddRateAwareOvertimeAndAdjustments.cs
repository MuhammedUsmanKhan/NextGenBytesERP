using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRateAwareOvertimeAndAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000002"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000003"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000004"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000006"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000007"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000008"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a7b8c9d0-e1f2-3456-ab23-456789012345"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("b8c9d0e1-f2a3-4567-bc34-567890123456"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("c9d0e1f2-a3b4-5678-cd45-678901234567"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("d0e1f2a3-b4c5-6789-de56-789012345678"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("d4e5f6a7-b8c9-0123-def1-234567890123"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("f2a3b4c5-d6e7-8901-f123-456789012345"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("f6a7b8c9-d0e1-2345-f123-456789012345"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000002"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000003"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000006"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000007"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a7b8c9d0-e1f2-3456-ab23-456789012345"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("b8c9d0e1-f2a3-4567-bc34-567890123456"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("d4e5f6a7-b8c9-0123-def1-234567890123"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("f2a3b4c5-d6e7-8901-f123-456789012345"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a7b8c9d0-e1f2-3456-ab23-456789012345"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("d4e5f6a7-b8c9-0123-def1-234567890123"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"));

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901"));

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a7b8c9d0-e1f2-3456-ab23-456789012345"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("b8c9d0e1-f2a3-4567-bc34-567890123456"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("c9d0e1f2-a3b4-5678-cd45-678901234567"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("d4e5f6a7-b8c9-0123-def1-234567890123"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("f6a7b8c9-d0e1-2345-f123-456789012345"));

            migrationBuilder.AddColumn<string>(
                name: "OvertimeBreakdownSnapshot",
                table: "Payslips",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<Guid>(
                name: "OvertimePolicyId",
                table: "Departments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AppliedOvertimePolicyId",
                table: "DailyAttendances",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OvertimeApprovedMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "OvertimeCalculatedAmount",
                table: "DailyAttendances",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OvertimeExcludedMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "OvertimeHourlyRateSnapshot",
                table: "DailyAttendances",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OvertimeMultiplierSnapshot",
                table: "DailyAttendances",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OvertimePendingMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "OvertimeRateType",
                table: "DailyAttendances",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OvertimeRejectedMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "OvertimeWorkedMinutes",
                table: "DailyAttendances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ApprovedAdjustmentsOvertimeAmount",
                table: "AttendanceSummaries",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "ApprovedAdjustmentsOvertimeMinutes",
                table: "AttendanceSummaries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "FinalPayableOvertimeAmount",
                table: "AttendanceSummaries",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "OvertimeRateBreakdownJson",
                table: "AttendanceSummaries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "MonthlyOvertimeAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MonthYear = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    SpecificWorkDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DailyAttendanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Type = table.Column<int>(type: "int", nullable: false),
                    OvertimeRateType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AdjustmentMinutes = table.Column<int>(type: "int", nullable: false),
                    MultiplierSnapshot = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    HourlyRateSnapshot = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CalculationBase = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AdjustmentAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthlyOvertimeAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MonthlyOvertimeAdjustments_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OvertimePolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsOvertimeEligible = table.Column<bool>(type: "bit", nullable: false),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    ThresholdMinutes = table.Column<int>(type: "int", nullable: false),
                    MinOvertimeBlockMinutes = table.Column<int>(type: "int", nullable: false),
                    RoundingMethod = table.Column<int>(type: "int", nullable: false),
                    RoundingIntervalMinutes = table.Column<int>(type: "int", nullable: false),
                    MaxDailyOvertimeMinutes = table.Column<int>(type: "int", nullable: false),
                    MaxMonthlyOvertimeMinutes = table.Column<int>(type: "int", nullable: false),
                    DayTypeRulesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    CalculationBase = table.Column<int>(type: "int", nullable: false),
                    CompensationType = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsCompanyDefault = table.Column<bool>(type: "bit", nullable: false),
                    TargetCategory = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OvertimePolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OvertimeRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DailyAttendanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AuthorizedStartTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    AuthorizedEndTime = table.Column<TimeOnly>(type: "time", nullable: true),
                    AuthorizedMinutes = table.Column<int>(type: "int", nullable: false),
                    ActualWorkedMinutes = table.Column<int>(type: "int", nullable: false),
                    ApprovedMinutes = table.Column<int>(type: "int", nullable: false),
                    OvertimeRateType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AppliedMultiplier = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    RequestReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ApprovalDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OvertimeRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OvertimeRequests_DailyAttendances_DailyAttendanceId",
                        column: x => x.DailyAttendanceId,
                        principalTable: "DailyAttendances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OvertimeRequests_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeOvertimePolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OvertimePolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeOvertimePolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeOvertimePolicies_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeOvertimePolicies_OvertimePolicies_OvertimePolicyId",
                        column: x => x.OvertimePolicyId,
                        principalTable: "OvertimePolicies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"),
                columns: new[] { "Description", "Name" },
                values: new object[] { "Edit users", "Users.Edit" });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000010"), "View overtime policies and assignments", "OvertimePolicy.View" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000011"), "Create, edit and assign overtime policies", "OvertimePolicy.Manage" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000012"), "View overtime requests and queues", "OvertimeRequest.View" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000013"), "Approve or reject overtime requests", "OvertimeRequest.Approve" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000014"), "Create and approve monthly overtime adjustments", "OvertimeAdjustment.Manage" },
                    { new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"), "View orders", "Orders.View" },
                    { new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901"), "Edit orders", "Orders.Edit" },
                    { new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012"), "Delete orders", "Orders.Delete" },
                    { new Guid("d4e5f6a7-b8c9-0123-de01-234567890123"), "View users", "Users.View" },
                    { new Guid("f6a7b8c9-d0e1-2345-fa23-456789012345"), "Delete users", "Users.Delete" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000002"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000003"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000004"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000006"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000007"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000008"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("d0e1f2a3-b4c5-6789-de56-789012345678"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("f2a3b4c5-d6e7-8901-f123-456789012345"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000002"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000003"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000006"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000007"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("f2a3b4c5-d6e7-8901-f123-456789012345"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") },
                    { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") }
                });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "ConcurrencyStamp", "Description", "Name", "NormalizedName" },
                values: new object[,]
                {
                    { new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890"), "e727cd96-79be-4860-9ff8-c4fcb0e267f6", "Full system access", "Admin", "ADMIN" },
                    { new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901"), "0002ffa9-791c-4d5a-874c-450a380349e4", "Can view and edit records", "Editor", "EDITOR" },
                    { new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012"), "8d31f82b-ad70-4602-a000-23e1e7f5d4f2", "Read-only access", "Viewer", "VIEWER" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000010"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000011"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000012"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000013"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000014"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("d4e5f6a7-b8c9-0123-de01-234567890123"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("f6a7b8c9-d0e1-2345-fa23-456789012345"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000010"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000011"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000012"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000013"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000014"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("d4e5f6a7-b8c9-0123-de01-234567890123"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000010"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000012"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") },
                    { new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") },
                    { new Guid("d4e5f6a7-b8c9-0123-de01-234567890123"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Departments_OvertimePolicyId",
                table: "Departments",
                column: "OvertimePolicyId");

            migrationBuilder.CreateIndex(
                name: "IX_DailyAttendances_AppliedOvertimePolicyId",
                table: "DailyAttendances",
                column: "AppliedOvertimePolicyId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeOvertimePolicies_EmployeeId_EffectiveFrom",
                table: "EmployeeOvertimePolicies",
                columns: new[] { "EmployeeId", "EffectiveFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeOvertimePolicies_OvertimePolicyId",
                table: "EmployeeOvertimePolicies",
                column: "OvertimePolicyId");

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyOvertimeAdjustments_EmployeeId_MonthYear",
                table: "MonthlyOvertimeAdjustments",
                columns: new[] { "EmployeeId", "MonthYear" });

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyOvertimeAdjustments_Status",
                table: "MonthlyOvertimeAdjustments",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OvertimePolicies_IsActive",
                table: "OvertimePolicies",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_OvertimePolicies_IsCompanyDefault",
                table: "OvertimePolicies",
                column: "IsCompanyDefault");

            migrationBuilder.CreateIndex(
                name: "IX_OvertimePolicies_Name",
                table: "OvertimePolicies",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OvertimePolicies_TargetCategory",
                table: "OvertimePolicies",
                column: "TargetCategory");

            migrationBuilder.CreateIndex(
                name: "IX_OvertimeRequests_DailyAttendanceId",
                table: "OvertimeRequests",
                column: "DailyAttendanceId");

            migrationBuilder.CreateIndex(
                name: "IX_OvertimeRequests_EmployeeId_WorkDate",
                table: "OvertimeRequests",
                columns: new[] { "EmployeeId", "WorkDate" });

            migrationBuilder.CreateIndex(
                name: "IX_OvertimeRequests_Status",
                table: "OvertimeRequests",
                column: "Status");

            migrationBuilder.AddForeignKey(
                name: "FK_DailyAttendances_OvertimePolicies_AppliedOvertimePolicyId",
                table: "DailyAttendances",
                column: "AppliedOvertimePolicyId",
                principalTable: "OvertimePolicies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_OvertimePolicies_OvertimePolicyId",
                table: "Departments",
                column: "OvertimePolicyId",
                principalTable: "OvertimePolicies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DailyAttendances_OvertimePolicies_AppliedOvertimePolicyId",
                table: "DailyAttendances");

            migrationBuilder.DropForeignKey(
                name: "FK_Departments_OvertimePolicies_OvertimePolicyId",
                table: "Departments");

            migrationBuilder.DropTable(
                name: "EmployeeOvertimePolicies");

            migrationBuilder.DropTable(
                name: "MonthlyOvertimeAdjustments");

            migrationBuilder.DropTable(
                name: "OvertimeRequests");

            migrationBuilder.DropTable(
                name: "OvertimePolicies");

            migrationBuilder.DropIndex(
                name: "IX_Departments_OvertimePolicyId",
                table: "Departments");

            migrationBuilder.DropIndex(
                name: "IX_DailyAttendances_AppliedOvertimePolicyId",
                table: "DailyAttendances");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000002"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000003"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000004"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000006"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000007"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000008"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000010"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000011"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000012"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000013"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000014"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("d0e1f2a3-b4c5-6789-de56-789012345678"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("d4e5f6a7-b8c9-0123-de01-234567890123"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("f2a3b4c5-d6e7-8901-f123-456789012345"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("f6a7b8c9-d0e1-2345-fa23-456789012345"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000002"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000003"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000006"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000007"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000010"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000011"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000012"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000013"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000014"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("d4e5f6a7-b8c9-0123-de01-234567890123"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("f2a3b4c5-d6e7-8901-f123-456789012345"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000010"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000012"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("d4e5f6a7-b8c9-0123-de01-234567890123"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890"));

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901"));

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000010"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000011"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000012"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000013"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000014"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("d4e5f6a7-b8c9-0123-de01-234567890123"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("f6a7b8c9-d0e1-2345-fa23-456789012345"));

            migrationBuilder.DropColumn(
                name: "OvertimeBreakdownSnapshot",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "OvertimePolicyId",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "AppliedOvertimePolicyId",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimeApprovedMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimeCalculatedAmount",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimeExcludedMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimeHourlyRateSnapshot",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimeMultiplierSnapshot",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimePendingMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimeRateType",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimeRejectedMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "OvertimeWorkedMinutes",
                table: "DailyAttendances");

            migrationBuilder.DropColumn(
                name: "ApprovedAdjustmentsOvertimeAmount",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "ApprovedAdjustmentsOvertimeMinutes",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "FinalPayableOvertimeAmount",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "OvertimeRateBreakdownJson",
                table: "AttendanceSummaries");

            migrationBuilder.UpdateData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"),
                columns: new[] { "Description", "Name" },
                values: new object[] { "Edit orders", "Orders.Edit" });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[,]
                {
                    { new Guid("a7b8c9d0-e1f2-3456-ab23-456789012345"), "View users", "Users.View" },
                    { new Guid("b8c9d0e1-f2a3-4567-bc34-567890123456"), "Edit users", "Users.Edit" },
                    { new Guid("c9d0e1f2-a3b4-5678-cd45-678901234567"), "Delete users", "Users.Delete" },
                    { new Guid("d4e5f6a7-b8c9-0123-def1-234567890123"), "View orders", "Orders.View" },
                    { new Guid("f6a7b8c9-d0e1-2345-f123-456789012345"), "Delete orders", "Orders.Delete" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000002"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000003"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000004"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000006"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000007"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000008"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("d0e1f2a3-b4c5-6789-de56-789012345678"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("f2a3b4c5-d6e7-8901-f123-456789012345"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000002"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000003"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000006"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000007"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("f2a3b4c5-d6e7-8901-f123-456789012345"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000001"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000005"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") },
                    { new Guid("e1f2a3b4-c5d6-7890-ef12-345678901234"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") }
                });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "ConcurrencyStamp", "Description", "Name", "NormalizedName" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890"), "e727cd96-79be-4860-9ff8-c4fcb0e267f6", "Full system access", "Admin", "ADMIN" },
                    { new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901"), "0002ffa9-791c-4d5a-874c-450a380349e4", "Can view and edit records", "Editor", "EDITOR" },
                    { new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012"), "8d31f82b-ad70-4602-a000-23e1e7f5d4f2", "Read-only access", "Viewer", "VIEWER" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a7b8c9d0-e1f2-3456-ab23-456789012345"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("b8c9d0e1-f2a3-4567-bc34-567890123456"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("c9d0e1f2-a3b4-5678-cd45-678901234567"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("d4e5f6a7-b8c9-0123-def1-234567890123"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("f6a7b8c9-d0e1-2345-f123-456789012345"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a7b8c9d0-e1f2-3456-ab23-456789012345"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("b8c9d0e1-f2a3-4567-bc34-567890123456"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("d4e5f6a7-b8c9-0123-def1-234567890123"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") },
                    { new Guid("a7b8c9d0-e1f2-3456-ab23-456789012345"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") },
                    { new Guid("d4e5f6a7-b8c9-0123-def1-234567890123"), new Guid("c3d4e5f6-a7b8-9012-cdef-123456789012") }
                });
        }
    }
}
