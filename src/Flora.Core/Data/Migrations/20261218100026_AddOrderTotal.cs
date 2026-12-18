using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Flora.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderTotal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "total_kopecks",
                table: "orders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddCheckConstraint(
                name: "ck_orders_total_nonnegative",
                table: "orders",
                sql: "total_kopecks >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_orders_total_nonnegative",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "total_kopecks",
                table: "orders");
        }
    }
}
