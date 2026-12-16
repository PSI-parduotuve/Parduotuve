using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace EShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTradeOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TradeOfferId",
                table: "Shipments",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TradeOffers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ConversationId = table.Column<int>(type: "integer", nullable: false),
                    ProposerId = table.Column<string>(type: "text", nullable: false),
                    ReceiverId = table.Column<string>(type: "text", nullable: false),
                    OfferedItemId = table.Column<int>(type: "integer", nullable: false),
                    RequestedItemId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RespondedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeOffers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Shipments_TradeOfferId",
                table: "Shipments",
                column: "TradeOfferId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeOffers_ConversationId",
                table: "TradeOffers",
                column: "ConversationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TradeOffers");

            migrationBuilder.DropIndex(
                name: "IX_Shipments_TradeOfferId",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "TradeOfferId",
                table: "Shipments");
        }
    }
}
