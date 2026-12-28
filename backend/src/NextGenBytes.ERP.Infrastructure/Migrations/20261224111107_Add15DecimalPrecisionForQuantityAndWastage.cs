using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Add15DecimalPrecisionForQuantityAndWastage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "salesorderitems",
                type: "decimal(33,15)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)");

            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "OpeningStocks",
                type: "decimal(33,15)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)");

            migrationBuilder.AlterColumn<decimal>(
                name: "WastagePercentage",
                table: "ItemRecipeItems",
                type: "decimal(18,15)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(5,2)",
                oldDefaultValue: 0m);

            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "ItemRecipeItems",
                type: "decimal(33,15)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,8)");

            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "InventoryTransactions",
                type: "decimal(33,15)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)");

            migrationBuilder.DropColumn(
                name: "AvailableQuantity",
                table: "Inventories");

            migrationBuilder.AlterColumn<decimal>(
                name: "ReservedQuantity",
                table: "Inventories",
                type: "decimal(33,15)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldDefaultValue: 0m);

            migrationBuilder.AlterColumn<decimal>(
                name: "ReorderLevel",
                table: "Inventories",
                type: "decimal(33,15)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "QuantityOnHand",
                table: "Inventories",
                type: "decimal(33,15)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldDefaultValue: 0m);

            migrationBuilder.AlterColumn<decimal>(
                name: "MinStock",
                table: "Inventories",
                type: "decimal(33,15)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "MaxStock",
                table: "Inventories",
                type: "decimal(33,15)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,4)",
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AvailableQuantity",
                table: "Inventories",
                type: "decimal(34,15)",
                nullable: false,
                computedColumnSql: "[QuantityOnHand] - [ReservedQuantity]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "salesorderitems",
                type: "decimal(18,4)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)");

            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "OpeningStocks",
                type: "decimal(18,4)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)");

            migrationBuilder.AlterColumn<decimal>(
                name: "WastagePercentage",
                table: "ItemRecipeItems",
                type: "decimal(5,2)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,15)",
                oldDefaultValue: 0m);

            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "ItemRecipeItems",
                type: "decimal(18,8)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)");

            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "InventoryTransactions",
                type: "decimal(18,4)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)");

            migrationBuilder.DropColumn(
                name: "AvailableQuantity",
                table: "Inventories");

            migrationBuilder.AlterColumn<decimal>(
                name: "ReservedQuantity",
                table: "Inventories",
                type: "decimal(18,4)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)",
                oldDefaultValue: 0m);

            migrationBuilder.AlterColumn<decimal>(
                name: "ReorderLevel",
                table: "Inventories",
                type: "decimal(18,4)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "QuantityOnHand",
                table: "Inventories",
                type: "decimal(18,4)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)",
                oldDefaultValue: 0m);

            migrationBuilder.AlterColumn<decimal>(
                name: "MinStock",
                table: "Inventories",
                type: "decimal(18,4)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "MaxStock",
                table: "Inventories",
                type: "decimal(18,4)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)",
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AvailableQuantity",
                table: "Inventories",
                type: "decimal(18,4)",
                nullable: false,
                computedColumnSql: "[QuantityOnHand] - [ReservedQuantity]");
        }
    }
}
