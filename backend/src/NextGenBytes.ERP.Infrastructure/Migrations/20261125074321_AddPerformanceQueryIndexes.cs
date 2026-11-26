using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPerformanceQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_salesorder_CustomerId",
                table: "salesorder");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransactions_ProductId",
                table: "InventoryTransactions");

            migrationBuilder.DropIndex(
                name: "IX_Employees_DepartmentId",
                table: "Employees");

            migrationBuilder.CreateIndex(
                name: "IX_ShiftRosterAssignments_Date_EmployeeId",
                table: "ShiftRosterAssignments",
                columns: new[] { "Date", "EmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_salesorder_CustomerId_OrderDate",
                table: "salesorder",
                columns: new[] { "CustomerId", "OrderDate" });

            migrationBuilder.CreateIndex(
                name: "IX_salesorder_OrderDate_Status",
                table: "salesorder",
                columns: new[] { "OrderDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OvertimeRequests_WorkDate_Status",
                table: "OvertimeRequests",
                columns: new[] { "WorkDate", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyOvertimeAdjustments_MonthYear_Status",
                table: "MonthlyOvertimeAdjustments",
                columns: new[] { "MonthYear", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_ProductId_WarehouseId_TransactionDate",
                table: "InventoryTransactions",
                columns: new[] { "ProductId", "WarehouseId", "TransactionDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Employees_DepartmentId_Status",
                table: "Employees",
                columns: new[] { "DepartmentId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Employees_Status_Category",
                table: "Employees",
                columns: new[] { "Status", "Category" },
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_DailyAttendances_Date_Source",
                table: "DailyAttendances",
                columns: new[] { "Date", "Source" });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyCalendarHolidays_IsRecurringYearly_Date",
                table: "CompanyCalendarHolidays",
                columns: new[] { "IsRecurringYearly", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_BiometricDevices_IsActive_Status",
                table: "BiometricDevices",
                columns: new[] { "IsActive", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_CreatedAt",
                table: "AuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Entity_CreatedAt",
                table: "AuditLogs",
                columns: new[] { "Entity", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSummaries_MonthYear_IsManualOverride",
                table: "AttendanceSummaries",
                columns: new[] { "MonthYear", "IsManualOverride" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceSummaries_MonthYear_PendingOvertimeMinutes",
                table: "AttendanceSummaries",
                columns: new[] { "MonthYear", "PendingOvertimeMinutes" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ShiftRosterAssignments_Date_EmployeeId",
                table: "ShiftRosterAssignments");

            migrationBuilder.DropIndex(
                name: "IX_salesorder_CustomerId_OrderDate",
                table: "salesorder");

            migrationBuilder.DropIndex(
                name: "IX_salesorder_OrderDate_Status",
                table: "salesorder");

            migrationBuilder.DropIndex(
                name: "IX_OvertimeRequests_WorkDate_Status",
                table: "OvertimeRequests");

            migrationBuilder.DropIndex(
                name: "IX_MonthlyOvertimeAdjustments_MonthYear_Status",
                table: "MonthlyOvertimeAdjustments");

            migrationBuilder.DropIndex(
                name: "IX_InventoryTransactions_ProductId_WarehouseId_TransactionDate",
                table: "InventoryTransactions");

            migrationBuilder.DropIndex(
                name: "IX_Employees_DepartmentId_Status",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_Employees_Status_Category",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_DailyAttendances_Date_Source",
                table: "DailyAttendances");

            migrationBuilder.DropIndex(
                name: "IX_CompanyCalendarHolidays_IsRecurringYearly_Date",
                table: "CompanyCalendarHolidays");

            migrationBuilder.DropIndex(
                name: "IX_BiometricDevices_IsActive_Status",
                table: "BiometricDevices");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_CreatedAt",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AuditLogs_Entity_CreatedAt",
                table: "AuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceSummaries_MonthYear_IsManualOverride",
                table: "AttendanceSummaries");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceSummaries_MonthYear_PendingOvertimeMinutes",
                table: "AttendanceSummaries");

            migrationBuilder.CreateIndex(
                name: "IX_salesorder_CustomerId",
                table: "salesorder",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryTransactions_ProductId",
                table: "InventoryTransactions",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_DepartmentId",
                table: "Employees",
                column: "DepartmentId");
        }
    }
}
