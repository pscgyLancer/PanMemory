using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PanMemory.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ponytail: 上次部分应用失败后，数据库可能残留 account_id 列或 accounts 表，先幂等清理（MySQL 8.0 之前不支持 DROP ... IF EXISTS）
            migrationBuilder.Sql(@"
SET @s = (SELECT IF(
  (SELECT COUNT(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'holdings' AND INDEX_NAME = 'IX_holdings_account_id') > 0,
  'ALTER TABLE holdings DROP INDEX IX_holdings_account_id',
  'SELECT 1'
));
PREPARE stmt FROM @s; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
            migrationBuilder.Sql(@"
SET @s = (SELECT IF(
  (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'holdings' AND COLUMN_NAME = 'account_id') > 0,
  'ALTER TABLE holdings DROP COLUMN account_id',
  'SELECT 1'
));
PREPARE stmt FROM @s; EXECUTE stmt; DEALLOCATE PREPARE stmt;");
            migrationBuilder.Sql("DROP TABLE IF EXISTS accounts");

            migrationBuilder.AddColumn<long>(
                name: "account_id",
                table: "holdings",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "accounts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    created_at = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_accounts", x => x.Id);
                });

            // ponytail: 给现有 holdings 一个默认账户（id=1, name='默认账户'），避免外键约束失败
            migrationBuilder.Sql("INSERT INTO accounts (Id, Name, created_at) VALUES (1, '默认账户', UTC_TIMESTAMP()) ON DUPLICATE KEY UPDATE Name=Name");
            migrationBuilder.Sql("UPDATE holdings SET account_id = 1 WHERE account_id = 0");

            migrationBuilder.CreateIndex(
                name: "IX_holdings_account_id",
                table: "holdings",
                column: "account_id");

            migrationBuilder.AddForeignKey(
                name: "FK_holdings_accounts_account_id",
                table: "holdings",
                column: "account_id",
                principalTable: "accounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_holdings_accounts_account_id",
                table: "holdings");

            migrationBuilder.DropTable(
                name: "accounts");

            migrationBuilder.DropIndex(
                name: "IX_holdings_account_id",
                table: "holdings");

            migrationBuilder.DropColumn(
                name: "account_id",
                table: "holdings");
        }
    }
}
