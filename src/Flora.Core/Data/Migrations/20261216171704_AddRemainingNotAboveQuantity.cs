using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Flora.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRemainingNotAboveQuantity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_flower_batches_remaining_not_above_quantity",
                table: "flower_batches",
                sql: "remaining <= quantity");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_flower_batches_remaining_not_above_quantity",
                table: "flower_batches");
        }
    }
}
