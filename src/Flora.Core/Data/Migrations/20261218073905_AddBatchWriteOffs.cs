using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Flora.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBatchWriteOffs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "batch_write_offs",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    batch_id = table.Column<long>(type: "INTEGER", nullable: false),
                    quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    reason = table.Column<string>(type: "TEXT", nullable: false),
                    date = table.Column<DateOnly>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_batch_write_offs", x => x.id);
                    table.CheckConstraint("ck_batch_write_offs_quantity_positive", "quantity > 0");
                    table.ForeignKey(
                        name: "FK_batch_write_offs_flower_batches_batch_id",
                        column: x => x.batch_id,
                        principalTable: "flower_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_batch_write_offs_batch_id",
                table: "batch_write_offs",
                column: "batch_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "batch_write_offs");
        }
    }
}
