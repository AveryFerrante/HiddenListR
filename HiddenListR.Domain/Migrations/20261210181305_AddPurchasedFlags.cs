using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HiddenListR.Domain.Migrations
{
    /// <inheritdoc />
    public partial class AddPurchasedFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPurchased",
                table: "WishListItemPurchases",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsPurchased",
                table: "CustomWishListItems",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsPurchased",
                table: "WishListItemPurchases");

            migrationBuilder.DropColumn(
                name: "IsPurchased",
                table: "CustomWishListItems");
        }
    }
}
