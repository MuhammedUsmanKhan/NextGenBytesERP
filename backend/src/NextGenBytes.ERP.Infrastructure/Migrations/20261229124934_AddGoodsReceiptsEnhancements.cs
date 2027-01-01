using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddGoodsReceiptsEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsShortClosed",
                table: "PurchaseOrders",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ShortCloseReason",
                table: "PurchaseOrders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ShortClosedAt",
                table: "PurchaseOrders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShortClosedBy",
                table: "PurchaseOrders",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContainerNumber",
                table: "GoodsReceipts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DcNumber",
                table: "GoodsReceipts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DeleteReason",
                table: "GoodsReceipts",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "GoodsReceipts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeletedBy",
                table: "GoodsReceipts",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "GoodsReceipts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsInvoiced",
                table: "GoodsReceipts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "GoodsReceipts",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<string>(
                name: "SealNumber",
                table: "GoodsReceipts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "GoodsReceipts",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Received");

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "GoodsReceipts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedBy",
                table: "GoodsReceipts",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleNumber",
                table: "GoodsReceipts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VendorAddress",
                table: "GoodsReceipts",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VendorId",
                table: "GoodsReceipts",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "GoodsReceiptItems",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LotNumber",
                table: "GoodsReceiptItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PreviousAverageCost",
                table: "GoodsReceiptItems",
                type: "decimal(18,4)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PreviousQuantityOnHand",
                table: "GoodsReceiptItems",
                type: "decimal(33,15)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "GoodsReceiptItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "GoodsReceiptClaimAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GoodsReceiptItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseOrderClaimId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StockReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(33,15)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceiptClaimAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptClaimAllocations_GoodsReceiptItems_GoodsReceiptItemId",
                        column: x => x.GoodsReceiptItemId,
                        principalTable: "GoodsReceiptItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptClaimAllocations_PurchaseOrderClaims_PurchaseOrderClaimId",
                        column: x => x.PurchaseOrderClaimId,
                        principalTable: "PurchaseOrderClaims",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000031"), "View goods receiving notes", "GoodsReceipts.View" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000032"), "Create goods receiving notes", "GoodsReceipts.Create" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000033"), "Edit goods receiving notes", "GoodsReceipts.Edit" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000034"), "Delete goods receiving notes", "GoodsReceipts.Delete" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000035"), "Print goods receiving notes", "GoodsReceipts.Print" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000031"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000032"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000033"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000034"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000035"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000031"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000032"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000033"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000035"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000031"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_VendorId_DcNumber",
                table: "GoodsReceipts",
                columns: new[] { "VendorId", "DcNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptClaimAllocations_GoodsReceiptItemId",
                table: "GoodsReceiptClaimAllocations",
                column: "GoodsReceiptItemId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptClaimAllocations_PurchaseOrderClaimId",
                table: "GoodsReceiptClaimAllocations",
                column: "PurchaseOrderClaimId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptClaimAllocations_StockReservationId",
                table: "GoodsReceiptClaimAllocations",
                column: "StockReservationId");

            migrationBuilder.Sql(@"
                UPDATE gr
                SET gr.VendorId = po.VendorId,
                    gr.VendorAddress = COALESCE(gr.VendorAddress, po.VendorAddress)
                FROM GoodsReceipts gr
                INNER JOIN PurchaseOrders po ON po.Id = gr.PurchaseOrderId;

                UPDATE PurchaseOrders
                SET Status = 'Closed'
                WHERE Status = 'Received';
            ");

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceipts_Vendors_VendorId",
                table: "GoodsReceipts",
                column: "VendorId",
                principalTable: "Vendors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceipts_Vendors_VendorId",
                table: "GoodsReceipts");

            migrationBuilder.DropTable(
                name: "GoodsReceiptClaimAllocations");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceipts_VendorId_DcNumber",
                table: "GoodsReceipts");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000031"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000032"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000033"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000034"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000035"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000031"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000032"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000033"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000035"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000031"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000031"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000032"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000033"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000034"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000035"));

            migrationBuilder.DropColumn(
                name: "IsShortClosed",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ShortCloseReason",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ShortClosedAt",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ShortClosedBy",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ContainerNumber",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "DcNumber",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "DeleteReason",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "DeletedBy",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "IsInvoiced",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "SealNumber",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "UpdatedBy",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "VehicleNumber",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "VendorAddress",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "VendorId",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "GoodsReceiptItems");

            migrationBuilder.DropColumn(
                name: "LotNumber",
                table: "GoodsReceiptItems");

            migrationBuilder.DropColumn(
                name: "PreviousAverageCost",
                table: "GoodsReceiptItems");

            migrationBuilder.DropColumn(
                name: "PreviousQuantityOnHand",
                table: "GoodsReceiptItems");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "GoodsReceiptItems");
        }
    }
}
