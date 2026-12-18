using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Flora.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderStockUses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "order_stock_uses",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    order_id = table.Column<long>(type: "INTEGER", nullable: false),
                    batch_id = table.Column<long>(type: "INTEGER", nullable: false),
                    quantity = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_order_stock_uses", x => x.id);
                    table.CheckConstraint("ck_order_stock_uses_quantity_positive", "quantity > 0");
                    table.ForeignKey(
                        name: "FK_order_stock_uses_flower_batches_batch_id",
                        column: x => x.batch_id,
                        principalTable: "flower_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_order_stock_uses_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_order_stock_uses_batch_id",
                table: "order_stock_uses",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "IX_order_stock_uses_order_id",
                table: "order_stock_uses",
                column: "order_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_stock_uses");
        }
    }
}
