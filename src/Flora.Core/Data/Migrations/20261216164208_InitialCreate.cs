using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Flora.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "clients",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    phone = table.Column<string>(type: "TEXT", nullable: true),
                    note = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_clients", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "flowers",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    price_kopecks = table.Column<long>(type: "INTEGER", nullable: false),
                    shelf_life_days = table.Column<int>(type: "INTEGER", nullable: false),
                    note = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_flowers", x => x.id);
                    table.CheckConstraint("ck_flowers_price_nonnegative", "price_kopecks >= 0");
                    table.CheckConstraint("ck_flowers_shelf_life_positive", "shelf_life_days > 0");
                });

            migrationBuilder.CreateTable(
                name: "settings",
                columns: table => new
                {
                    key = table.Column<string>(type: "TEXT", nullable: false),
                    value = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settings", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "suppliers",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    phone = table.Column<string>(type: "TEXT", nullable: true),
                    note = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_suppliers", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "flower_batches",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    flower_id = table.Column<long>(type: "INTEGER", nullable: false),
                    supplier_id = table.Column<long>(type: "INTEGER", nullable: false),
                    quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    remaining = table.Column<int>(type: "INTEGER", nullable: false),
                    arrived_on = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    expires_on = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    purchase_price_kopecks = table.Column<long>(type: "INTEGER", nullable: false),
                    note = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_flower_batches", x => x.id);
                    table.CheckConstraint("ck_flower_batches_purchase_price_nonnegative", "purchase_price_kopecks >= 0");
                    table.CheckConstraint("ck_flower_batches_quantity_positive", "quantity > 0");
                    table.CheckConstraint("ck_flower_batches_remaining_nonnegative", "remaining >= 0");
                    table.ForeignKey(
                        name: "FK_flower_batches_flowers_flower_id",
                        column: x => x.flower_id,
                        principalTable: "flowers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_flower_batches_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "packaging",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    price_kopecks = table.Column<long>(type: "INTEGER", nullable: false),
                    supplier_id = table.Column<long>(type: "INTEGER", nullable: true),
                    note = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_packaging", x => x.id);
                    table.CheckConstraint("ck_packaging_price_nonnegative", "price_kopecks >= 0");
                    table.ForeignKey(
                        name: "FK_packaging_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bouquets",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    name = table.Column<string>(type: "TEXT", nullable: false),
                    kind = table.Column<string>(type: "TEXT", nullable: false),
                    packaging_id = table.Column<long>(type: "INTEGER", nullable: true),
                    price_kopecks = table.Column<long>(type: "INTEGER", nullable: true),
                    note = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bouquets", x => x.id);
                    table.CheckConstraint("ck_bouquets_kind", "kind IN ('ready', 'custom')");
                    table.CheckConstraint("ck_bouquets_price_nonnegative", "price_kopecks IS NULL OR price_kopecks >= 0");
                    table.ForeignKey(
                        name: "FK_bouquets_packaging_packaging_id",
                        column: x => x.packaging_id,
                        principalTable: "packaging",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "bouquet_items",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    bouquet_id = table.Column<long>(type: "INTEGER", nullable: false),
                    flower_id = table.Column<long>(type: "INTEGER", nullable: false),
                    quantity = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bouquet_items", x => x.id);
                    table.CheckConstraint("ck_bouquet_items_quantity_positive", "quantity > 0");
                    table.ForeignKey(
                        name: "FK_bouquet_items_bouquets_bouquet_id",
                        column: x => x.bouquet_id,
                        principalTable: "bouquets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_bouquet_items_flowers_flower_id",
                        column: x => x.flower_id,
                        principalTable: "flowers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "orders",
                columns: table => new
                {
                    id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    client_id = table.Column<long>(type: "INTEGER", nullable: false),
                    bouquet_id = table.Column<long>(type: "INTEGER", nullable: false),
                    created_on = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    ready_on = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    status = table.Column<string>(type: "TEXT", nullable: false),
                    delivery_needed = table.Column<bool>(type: "INTEGER", nullable: false),
                    address = table.Column<string>(type: "TEXT", nullable: true),
                    delivery_date = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    delivery_cost_kopecks = table.Column<long>(type: "INTEGER", nullable: false),
                    note = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_orders", x => x.id);
                    table.CheckConstraint("ck_orders_delivery_cost_nonnegative", "delivery_cost_kopecks >= 0");
                    table.CheckConstraint("ck_orders_status", "status IN ('new', 'in_progress', 'ready', 'delivered', 'cancelled')");
                    table.ForeignKey(
                        name: "FK_orders_bouquets_bouquet_id",
                        column: x => x.bouquet_id,
                        principalTable: "bouquets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_orders_clients_client_id",
                        column: x => x.client_id,
                        principalTable: "clients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_bouquet_items_bouquet_id",
                table: "bouquet_items",
                column: "bouquet_id");

            migrationBuilder.CreateIndex(
                name: "IX_bouquet_items_flower_id",
                table: "bouquet_items",
                column: "flower_id");

            migrationBuilder.CreateIndex(
                name: "ix_bouquets_kind",
                table: "bouquets",
                column: "kind");

            migrationBuilder.CreateIndex(
                name: "IX_bouquets_packaging_id",
                table: "bouquets",
                column: "packaging_id");

            migrationBuilder.CreateIndex(
                name: "ix_flower_batches_expires_on",
                table: "flower_batches",
                column: "expires_on");

            migrationBuilder.CreateIndex(
                name: "IX_flower_batches_flower_id",
                table: "flower_batches",
                column: "flower_id");

            migrationBuilder.CreateIndex(
                name: "IX_flower_batches_supplier_id",
                table: "flower_batches",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_flowers_name",
                table: "flowers",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_orders_bouquet_id",
                table: "orders",
                column: "bouquet_id");

            migrationBuilder.CreateIndex(
                name: "IX_orders_client_id",
                table: "orders",
                column: "client_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_status",
                table: "orders",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_packaging_name",
                table: "packaging",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_packaging_supplier_id",
                table: "packaging",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_suppliers_name",
                table: "suppliers",
                column: "name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bouquet_items");

            migrationBuilder.DropTable(
                name: "flower_batches");

            migrationBuilder.DropTable(
                name: "orders");

            migrationBuilder.DropTable(
                name: "settings");

            migrationBuilder.DropTable(
                name: "flowers");

            migrationBuilder.DropTable(
                name: "bouquets");

            migrationBuilder.DropTable(
                name: "clients");

            migrationBuilder.DropTable(
                name: "packaging");

            migrationBuilder.DropTable(
                name: "suppliers");
        }
    }
}
