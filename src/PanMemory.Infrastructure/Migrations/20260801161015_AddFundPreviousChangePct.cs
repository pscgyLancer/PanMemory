using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PanMemory.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFundPreviousChangePct : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "PreviousChangePct",
                table: "funds",
                type: "decimal(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PreviousChangePct",
                table: "funds");
        }
    }
}
