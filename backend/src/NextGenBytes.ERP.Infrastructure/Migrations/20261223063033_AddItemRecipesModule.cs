using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddItemRecipesModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ItemRecipes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutputQuantity = table.Column<decimal>(type: "decimal(18,8)", nullable: false, defaultValue: 1m),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItemRecipes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItemRecipes_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ItemRecipeItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemRecipeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(18,8)", nullable: false),
                    WastagePercentage = table.Column<decimal>(type: "decimal(5,2)", nullable: false, defaultValue: 0m),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItemRecipeItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ItemRecipeItems_ItemRecipes_ItemRecipeId",
                        column: x => x.ItemRecipeId,
                        principalTable: "ItemRecipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ItemRecipeItems_Products_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000025"), "View production item recipes", "Production.View" },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000026"), "Create, edit, duplicate, and delete item recipes", "Production.Manage" }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000025"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000026"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000025"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000026"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") },
                    { new Guid("a1b2c3d4-e5f6-7890-0000-000000000025"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ItemRecipeItems_ItemId",
                table: "ItemRecipeItems",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_ItemRecipeItems_ItemRecipeId_ItemId",
                table: "ItemRecipeItems",
                columns: new[] { "ItemRecipeId", "ItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ItemRecipes_RecipeCode",
                table: "ItemRecipes",
                column: "RecipeCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ItemRecipes_Status_UpdatedAt",
                table: "ItemRecipes",
                columns: new[] { "Status", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_ItemRecipes_ProductId_Active",
                table: "ItemRecipes",
                column: "ProductId",
                unique: true,
                filter: "[Status] = 'Active' AND [IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ItemRecipeItems");

            migrationBuilder.DropTable(
                name: "ItemRecipes");

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000025"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000026"), new Guid("c1a2b3c4-d5e6-7890-abcd-ef1234567890") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000025"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000026"), new Guid("d2b3c4d5-e6f7-8901-bcde-f12345678901") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("a1b2c3d4-e5f6-7890-0000-000000000025"), new Guid("e3c4d5e6-f7a8-9012-cdef-123456789012") });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000025"));

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("a1b2c3d4-e5f6-7890-0000-000000000026"));
        }
    }
}
