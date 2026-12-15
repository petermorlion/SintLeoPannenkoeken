using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SintLeoPannenkoeken.Blazor.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueContstraintsForOnlineImports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Add unique constraint on Bestellingen for (OnlineBestellingId, ScoutsjaarId)
            // This prevents duplicate imports of the same online order for the same scoutsjaar
            migrationBuilder.CreateIndex(
                name: "IX_Bestellingen_OnlineBestellingId_ScoutsjaarId",
                table: "Bestellingen",
                columns: new[] { "OnlineBestellingId", "ScoutsjaarId" },
                unique: true,
                filter: "OnlineBestellingId IS NOT NULL");

            // Add unique constraint on HangendeBestellingen for (OnlineBestellingId, ScoutsjaarId)
            // This prevents duplicate pending orders for the same online order and scoutsjaar
            migrationBuilder.CreateIndex(
                name: "IX_HangendeBestellingen_OnlineBestellingId_ScoutsjaarId",
                table: "HangendeBestellingen",
                columns: new[] { "OnlineBestellingId", "ScoutsjaarId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Bestellingen_OnlineBestellingId_ScoutsjaarId",
                table: "Bestellingen");

            migrationBuilder.DropIndex(
                name: "IX_HangendeBestellingen_OnlineBestellingId_ScoutsjaarId",
                table: "HangendeBestellingen");
        }
    }
}
