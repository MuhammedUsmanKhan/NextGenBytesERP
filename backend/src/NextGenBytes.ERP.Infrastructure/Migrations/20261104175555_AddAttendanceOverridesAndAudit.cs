using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceOverridesAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsManualOverride",
                table: "AttendanceSummaries",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastBiometricSyncAt",
                table: "AttendanceSummaries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LatestBiometricValues",
                table: "AttendanceSummaries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OriginalBiometricValues",
                table: "AttendanceSummaries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OverriddenAt",
                table: "AttendanceSummaries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OverriddenBy",
                table: "AttendanceSummaries",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OverriddenFields",
                table: "AttendanceSummaries",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "OverrideReason",
                table: "AttendanceSummaries",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "AttendanceSummaries",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "AttendanceSummaryAudits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SummaryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Field = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    OldValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NewValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceSummaryAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceSummaryAudits_AttendanceSummaries_SummaryId",
                        column: x => x.SummaryId,
                        principalTable: "AttendanceSummaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), "Override and manually correct attendance records", "Attendance.Override" });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSummaryAudits_SummaryId",
                table: "AttendanceSummaryAudits",
                column: "SummaryId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSummaryAudits_Timestamp",
                table: "AttendanceSummaryAudits",
                column: "Timestamp");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceSummaryAudits");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("a1b2c3d4-e5f6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("b2c3d4e5-f6a7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"));

            migrationBuilder.DropColumn(
                name: "IsManualOverride",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "LastBiometricSyncAt",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "LatestBiometricValues",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "OriginalBiometricValues",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "OverriddenAt",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "OverriddenBy",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "OverriddenFields",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "OverrideReason",
                table: "AttendanceSummaries");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "AttendanceSummaries");
        }
    }
}
