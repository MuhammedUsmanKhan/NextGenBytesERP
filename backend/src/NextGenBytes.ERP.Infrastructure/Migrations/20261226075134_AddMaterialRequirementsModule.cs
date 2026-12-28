using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddMaterialRequirementsModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MaterialRequirements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequirementNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RequirementDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    SalesOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UseFinishedStock = table.Column<bool>(type: "bit", nullable: false),
                    UseSemiFinishedStock = table.Column<bool>(type: "bit", nullable: false),
                    UseMaterialStock = table.Column<bool>(type: "bit", nullable: false),
                    CountOpenPOs = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialRequirements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaterialRequirements_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaterialRequirements_salesorder_SalesOrderId",
                        column: x => x.SalesOrderId,
                        principalTable: "salesorder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockReservations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReferenceType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservedQuantity = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Active"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ReleasedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReleasedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockReservations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockReservations_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockReservations_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MaterialRequirementBreakdownNodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MaterialRequirementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentNodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecipeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DemandQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    StockUsedQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    ToProduceQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialRequirementBreakdownNodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaterialRequirementBreakdownNodes_ItemRecipes_RecipeId",
                        column: x => x.RecipeId,
                        principalTable: "ItemRecipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaterialRequirementBreakdownNodes_MaterialRequirementBreakdownNodes_ParentNodeId",
                        column: x => x.ParentNodeId,
                        principalTable: "MaterialRequirementBreakdownNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaterialRequirementBreakdownNodes_MaterialRequirements_MaterialRequirementId",
                        column: x => x.MaterialRequirementId,
                        principalTable: "MaterialRequirements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaterialRequirementBreakdownNodes_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MaterialRequirementItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MaterialRequirementId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemRole = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RequiredQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    RoundedRequiredQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    AvailableStockQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    ReservedFromStockQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    OnOrderFreeQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    ToBuyQty = table.Column<decimal>(type: "decimal(33,15)", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialRequirementItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaterialRequirementItems_MaterialRequirements_MaterialRequirementId",
                        column: x => x.MaterialRequirementId,
                        principalTable: "MaterialRequirements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaterialRequirementItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirementBreakdownNodes_MaterialRequirementId_Depth_SortOrder",
                table: "MaterialRequirementBreakdownNodes",
                columns: new[] { "MaterialRequirementId", "Depth", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirementBreakdownNodes_ParentNodeId",
                table: "MaterialRequirementBreakdownNodes",
                column: "ParentNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirementBreakdownNodes_ProductId",
                table: "MaterialRequirementBreakdownNodes",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirementBreakdownNodes_RecipeId",
                table: "MaterialRequirementBreakdownNodes",
                column: "RecipeId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirementItems_MaterialRequirementId_SortOrder",
                table: "MaterialRequirementItems",
                columns: new[] { "MaterialRequirementId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirementItems_ProductId",
                table: "MaterialRequirementItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirements_RequirementNumber",
                table: "MaterialRequirements",
                column: "RequirementNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirements_Status_RequirementDate",
                table: "MaterialRequirements",
                columns: new[] { "Status", "RequirementDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialRequirements_WarehouseId",
                table: "MaterialRequirements",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "UX_MaterialRequirements_SalesOrderId_Confirmed",
                table: "MaterialRequirements",
                column: "SalesOrderId",
                unique: true,
                filter: "[Status] = 'Confirmed' AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_StockReservations_ProductId_WarehouseId_Status",
                table: "StockReservations",
                columns: new[] { "ProductId", "WarehouseId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_StockReservations_ReferenceType_ReferenceId_Status",
                table: "StockReservations",
                columns: new[] { "ReferenceType", "ReferenceId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_StockReservations_WarehouseId",
                table: "StockReservations",
                column: "WarehouseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MaterialRequirementBreakdownNodes");

            migrationBuilder.DropTable(
                name: "MaterialRequirementItems");

            migrationBuilder.DropTable(
                name: "StockReservations");

            migrationBuilder.DropTable(
                name: "MaterialRequirements");
        }
    }
}
