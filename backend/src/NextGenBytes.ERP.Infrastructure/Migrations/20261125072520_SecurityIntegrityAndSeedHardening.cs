using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SecurityIntegrityAndSeedHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RawPunchLogs_BiometricDeviceId_PunchTimestamp",
                table: "RawPunchLogs");

            migrationBuilder.DropIndex(
                name: "IX_RawPunchLogs_EmployeeId",
                table: "RawPunchLogs");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000011"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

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
                keyValues: new object[] { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.AddColumn<Guid>(
                name: "TokenFamilyId",
                table: "RefreshTokens",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "PayrollRuns",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "LoansAndAdvances",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Inventories",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000015"), "View employees, attendance, loans, and payroll runs", "Payroll.View" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000016"), "Create, edit, and calculate employees, shifts, loans, and draft payroll", "Payroll.Manage" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000017"), "Approve and lock payroll runs", "Payroll.Approve" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000018"), "Approve payroll runs with unresolved attendance or overtime overrides", "Payroll.Override" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000019"), "Manage biometric devices, sync logs, holidays, and attendance rules", "Biometric.Manage" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000020"), "View audit trail logs", "AuditLogs.View" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000021"), "View inventory balances and transactions", "Inventory.View" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000022"), "Create opening stock and manage inventory", "Inventory.Manage" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000023"), "View products", "Products.View" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000024"), "Create, edit, and delete products", "Products.Manage" }
                });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901"),
                column: "Description",
                value: "Can view and edit standard operational records");

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000015"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000016"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000017"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000018"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000019"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000020"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000021"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000022"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000023"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000024"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000015"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000021"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000022"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000023"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000024"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000015"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000021"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000023"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") }
                });

            migrationBuilder.Sql(@"
UPDATE RefreshTokens SET TokenFamilyId = Id WHERE TokenFamilyId = '00000000-0000-0000-0000-000000000000';
DELETE FROM RefreshTokens WHERE UserId NOT IN (SELECT Id FROM Users);
DELETE FROM RolePermissions WHERE RoleId NOT IN (SELECT Id FROM Roles);

;WITH DuplicatePunches AS (
    SELECT Id,
           ROW_NUMBER() OVER (
               PARTITION BY BiometricDeviceId, PunchTimestamp
               ORDER BY CASE WHEN EmployeeId IS NOT NULL THEN 0 ELSE 1 END, CreatedAt ASC, Id ASC
           ) AS rn
    FROM RawPunchLogs
)
DELETE FROM DuplicatePunches WHERE rn > 1;
");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_ExpiresAtUtc",
                table: "RefreshTokens",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_ReplacedByTokenId",
                table: "RefreshTokens",
                column: "ReplacedByTokenId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenFamilyId",
                table: "RefreshTokens",
                column: "TokenFamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId_RevokedAtUtc",
                table: "RefreshTokens",
                columns: new[] { "UserId", "RevokedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RawPunchLogs_BiometricDeviceId_PunchTimestamp",
                table: "RawPunchLogs",
                columns: new[] { "BiometricDeviceId", "PunchTimestamp" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RawPunchLogs_EmployeeId_PunchTimestamp",
                table: "RawPunchLogs",
                columns: new[] { "EmployeeId", "PunchTimestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_RawPunchLogs_PunchTimestamp",
                table: "RawPunchLogs",
                column: "PunchTimestamp",
                filter: "[EmployeeId] IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_RefreshTokens_Users_UserId",
                table: "RefreshTokens",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_RolePermissions_Roles_RoleId",
                table: "RolePermissions",
                column: "RoleId",
                principalTable: "Roles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RefreshTokens_Users_UserId",
                table: "RefreshTokens");

            migrationBuilder.DropForeignKey(
                name: "FK_RolePermissions_Roles_RoleId",
                table: "RolePermissions");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_ExpiresAtUtc",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_ReplacedByTokenId",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TokenFamilyId",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_UserId_RevokedAtUtc",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_RawPunchLogs_BiometricDeviceId_PunchTimestamp",
                table: "RawPunchLogs");

            migrationBuilder.DropIndex(
                name: "IX_RawPunchLogs_EmployeeId_PunchTimestamp",
                table: "RawPunchLogs");

            migrationBuilder.DropIndex(
                name: "IX_RawPunchLogs_PunchTimestamp",
                table: "RawPunchLogs");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000015"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000016"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000017"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000018"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000019"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000020"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000021"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000022"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000023"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000024"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000015"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000021"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000022"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000023"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000024"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000015"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000021"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000023"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000015"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000016"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000017"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000018"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000019"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000020"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000021"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000022"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000023"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000024"));

            migrationBuilder.DropColumn(
                name: "TokenFamilyId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "LoansAndAdvances");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Inventories");

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000009"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000011"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000013"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000014"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("e5f6a7b8-c9d0-1234-ef12-345678901234"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") }
                });

            migrationBuilder.UpdateData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901"),
                column: "Description",
                value: "Can view and edit records");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens",
                column: "TokenHash");

            migrationBuilder.CreateIndex(
                name: "IX_RawPunchLogs_BiometricDeviceId_PunchTimestamp",
                table: "RawPunchLogs",
                columns: new[] { "BiometricDeviceId", "PunchTimestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_RawPunchLogs_EmployeeId",
                table: "RawPunchLogs",
                column: "EmployeeId");
        }
    }
}
