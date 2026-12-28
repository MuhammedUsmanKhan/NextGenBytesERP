using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenameItemRecipeItemWastageToDecimal33_15 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "WastagePercentage",
                table: "ItemRecipeItems",
                newName: "Wastage");

            migrationBuilder.AlterColumn<decimal>(
                name: "Wastage",
                table: "ItemRecipeItems",
                type: "decimal(33,15)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,15)",
                oldDefaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Wastage",
                table: "ItemRecipeItems",
                newName: "WastagePercentage");

            migrationBuilder.AlterColumn<decimal>(
                name: "WastagePercentage",
                table: "ItemRecipeItems",
                type: "decimal(18,15)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(33,15)",
                oldDefaultValue: 0m);
        }
    }
}
