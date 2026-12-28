using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NextGenBytes.ERP.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveOutputQuantityAndRemarksFromItemRecipes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OutputQuantity",
                table: "ItemRecipes");

            migrationBuilder.DropColumn(
                name: "Remarks",
                table: "ItemRecipes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OutputQuantity",
                table: "ItemRecipes",
                type: "decimal(18,8)",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "Remarks",
                table: "ItemRecipes",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);
        }
    }
}
