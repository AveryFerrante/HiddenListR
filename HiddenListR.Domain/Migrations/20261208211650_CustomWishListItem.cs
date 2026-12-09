using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HiddenListR.Domain.Migrations
{
    /// <inheritdoc />
    public partial class CustomWishListItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomWishListItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EventId = table.Column<int>(type: "INTEGER", nullable: false),
                    OwnerUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedByUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    ProductUrl = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedDateUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedDateUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomWishListItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomWishListItems_Events_EventId",
                        column: x => x.EventId,
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CustomWishListItems_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CustomWishListItems_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomWishListItems_CreatedByUserId",
                table: "CustomWishListItems",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomWishListItems_EventId",
                table: "CustomWishListItems",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomWishListItems_OwnerUserId",
                table: "CustomWishListItems",
                column: "OwnerUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomWishListItems");
        }
    }
}
