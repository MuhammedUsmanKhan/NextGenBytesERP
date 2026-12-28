using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesOrderDepartments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SalesOrderDepartments",
                columns: table => new
                {
                    SalesOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderDepartments", x => new { x.SalesOrderId, x.DepartmentId });
                    table.ForeignKey(
                        name: "FK_SalesOrderDepartments_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesOrderDepartments_salesorder_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "salesorder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrderDepartments_DepartmentId",
                table: "SalesOrderDepartments",
                column: "DepartmentId");

            migrationBuilder.Sql("""
                INSERT INTO SalesOrderDepartments (SalesOrderId, DepartmentId)
                SELECT Id, DepartmentId
                FROM salesorder
                WHERE DepartmentId IS NOT NULL
                  AND NOT EXISTS (
                      SELECT 1
                      FROM SalesOrderDepartments sod
                      WHERE sod.SalesOrderId = salesorder.Id
                        AND sod.DepartmentId = salesorder.DepartmentId
                  );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalesOrderDepartments");
        }
    }
}
