using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PanMemory.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueHolding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_holdings_account_id",
                table: "holdings");

            migrationBuilder.CreateIndex(
                name: "IX_holdings_account_id_fund_code",
                table: "holdings",
                columns: new[] { "account_id", "fund_code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_holdings_account_id_fund_code",
                table: "holdings");

            migrationBuilder.CreateIndex(
                name: "IX_holdings_account_id",
                table: "holdings",
                column: "account_id");
        }
    }
}
