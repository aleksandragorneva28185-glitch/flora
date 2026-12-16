using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт схемы шага 1: все таблицы и журнал миграций на месте,
/// CHECK-и, уникальные индексы и внешние ключи RESTRICT/CASCADE
/// работают на уровне SQLite, а kind/status хранятся строками.
/// </summary>
public class SchemaContractTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private FloraDbContext NewDb() => _fixture.Factory.CreateDbContext();

    [Fact]
    public void Database_HasNineDomainTables_AndMigrationsHistory()
    {
        using FloraDbContext db = NewDb();
        List<string> tables = QueryStrings(
            db, "SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name");

        foreach (string expected in new[]
        {
            "suppliers", "flowers", "flower_batches", "packaging", "clients",
            "bouquets", "bouquet_items", "orders", "settings",
            "__EFMigrationsHistory",
        })
        {
            Assert.Contains(expected, tables);
        }
    }

    [Fact]
    public void Flower_NegativePrice_IsRejectedByCheckConstraint()
    {
        using FloraDbContext db = NewDb();
        db.Flowers.Add(new Flower
        {
            Name = "Роза", PriceKopecks = -1, ShelfLifeDays = 7,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void Flower_ZeroShelfLife_IsRejectedByCheckConstraint()
    {
        using FloraDbContext db = NewDb();
        db.Flowers.Add(new Flower
        {
            Name = "Тюльпан", PriceKopecks = 90_00, ShelfLifeDays = 0,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void FlowerBatch_ZeroQuantity_IsRejectedByCheckConstraint()
    {
        (long flowerId, long supplierId) = SeedFlowerAndSupplier();

        using FloraDbContext db = NewDb();
        db.FlowerBatches.Add(new FlowerBatch
        {
            FlowerId = flowerId,
            SupplierId = supplierId,
            Quantity = 0,
            Remaining = 0,
            ArrivedOn = new DateOnly(2026, 12, 1),
            ExpiresOn = new DateOnly(2026, 12, 8),
            PurchasePriceKopecks = 70_00,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void BouquetItem_ZeroQuantity_IsRejectedByCheckConstraint()
    {
        (long flowerId, _) = SeedFlowerAndSupplier();
        long bouquetId;
        using (FloraDbContext db = NewDb())
        {
            var bouquet = new Bouquet
            {
                Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
            };
            db.Bouquets.Add(bouquet);
            db.SaveChanges();
            bouquetId = bouquet.Id;
        }

        using (FloraDbContext db = NewDb())
        {
            db.BouquetItems.Add(new BouquetItem
            {
                BouquetId = bouquetId, FlowerId = flowerId, Quantity = 0,
            });

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public void Order_NegativeDeliveryCost_IsRejectedByCheckConstraint()
    {
        (long flowerId, long clientId) = SeedFlowerAndClient();
        long bouquetId;
        using (FloraDbContext db = NewDb())
        {
            var bouquet = new Bouquet
            {
                Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 1_500_00,
            };
            db.Bouquets.Add(bouquet);
            db.SaveChanges();
            bouquetId = bouquet.Id;
        }

        using (FloraDbContext db = NewDb())
        {
            db.Orders.Add(new Order
            {
                ClientId = clientId,
                BouquetId = bouquetId,
                CreatedOn = new DateOnly(2026, 12, 7),
                ReadyOn = new DateOnly(2026, 12, 8),
                Status = OrderStatus.New,
                DeliveryNeeded = true,
                DeliveryCostKopecks = -1,
            });

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public void Flower_DuplicateName_IsRejectedByUniqueIndex()
    {
        using (FloraDbContext db = NewDb())
        {
            db.Flowers.Add(new Flower
            {
                Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
            });
            db.SaveChanges();
        }

        using (FloraDbContext db = NewDb())
        {
            db.Flowers.Add(new Flower
            {
                Name = "Роза", PriceKopecks = 200_00, ShelfLifeDays = 5,
            });

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public void Supplier_DuplicateName_IsRejectedByUniqueIndex()
    {
        using (FloraDbContext db = NewDb())
        {
            db.Suppliers.Add(new Supplier { Name = "Теплица № 1" });
            db.SaveChanges();
        }

        using (FloraDbContext db = NewDb())
        {
            db.Suppliers.Add(new Supplier { Name = "Теплица № 1" });

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public void Packaging_DuplicateName_IsRejectedByUniqueIndex()
    {
        using (FloraDbContext db = NewDb())
        {
            db.Packagings.Add(new Packaging { Name = "Крафт", PriceKopecks = 120_00 });
            db.SaveChanges();
        }

        using (FloraDbContext db = NewDb())
        {
            db.Packagings.Add(new Packaging { Name = "Крафт", PriceKopecks = 150_00 });

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public void Flower_WithBatch_CannotBeDeletedByRestrictForeignKey()
    {
        (long flowerId, long supplierId) = SeedFlowerAndSupplier();
        using (FloraDbContext db = NewDb())
        {
            db.FlowerBatches.Add(new FlowerBatch
            {
                FlowerId = flowerId,
                SupplierId = supplierId,
                Quantity = 10,
                Remaining = 10,
                ArrivedOn = new DateOnly(2026, 12, 1),
                ExpiresOn = new DateOnly(2026, 12, 8),
                PurchasePriceKopecks = 70_00,
            });
            db.SaveChanges();
        }

        using (FloraDbContext db = NewDb())
        {
            Flower flower = db.Flowers.Single(f => f.Id == flowerId);
            db.Flowers.Remove(flower);

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }

        using FloraDbContext check = NewDb();
        Assert.NotNull(check.Flowers.SingleOrDefault(f => f.Id == flowerId));
    }

    [Fact]
    public void Supplier_WithBatch_CannotBeDeletedByRestrictForeignKey()
    {
        (long flowerId, long supplierId) = SeedFlowerAndSupplier();
        using (FloraDbContext db = NewDb())
        {
            db.FlowerBatches.Add(new FlowerBatch
            {
                FlowerId = flowerId,
                SupplierId = supplierId,
                Quantity = 10,
                Remaining = 10,
                ArrivedOn = new DateOnly(2026, 12, 1),
                ExpiresOn = new DateOnly(2026, 12, 8),
                PurchasePriceKopecks = 70_00,
            });
            db.SaveChanges();
        }

        using (FloraDbContext db = NewDb())
        {
            Supplier supplier = db.Suppliers.Single(s => s.Id == supplierId);
            db.Suppliers.Remove(supplier);

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }

        using FloraDbContext check = NewDb();
        Assert.NotNull(check.Suppliers.SingleOrDefault(s => s.Id == supplierId));
    }

    [Fact]
    public void Packaging_WithBouquet_CannotBeDeletedByRestrictForeignKey()
    {
        long packagingId;
        using (FloraDbContext db = NewDb())
        {
            var packaging = new Packaging { Name = "Крафт", PriceKopecks = 120_00 };
            db.Packagings.Add(packaging);
            db.SaveChanges();
            packagingId = packaging.Id;

            db.Bouquets.Add(new Bouquet
            {
                Name = "Нежность",
                Kind = BouquetKind.Ready,
                PackagingId = packagingId,
                PriceKopecks = 2_500_00,
            });
            db.SaveChanges();
        }

        using (FloraDbContext db = NewDb())
        {
            Packaging packaging = db.Packagings.Single(p => p.Id == packagingId);
            db.Packagings.Remove(packaging);

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }

        using FloraDbContext check = NewDb();
        Assert.NotNull(check.Packagings.SingleOrDefault(p => p.Id == packagingId));
    }

    [Fact]
    public void Client_WithOrder_CannotBeDeletedByRestrictForeignKey()
    {
        (long flowerId, long clientId) = SeedFlowerAndClient();
        using (FloraDbContext db = NewDb())
        {
            var bouquet = new Bouquet
            {
                Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 1_500_00,
            };
            db.Bouquets.Add(bouquet);
            db.SaveChanges();

            db.Orders.Add(new Order
            {
                ClientId = clientId,
                BouquetId = bouquet.Id,
                CreatedOn = new DateOnly(2026, 12, 7),
                ReadyOn = new DateOnly(2026, 12, 8),
                Status = OrderStatus.New,
                DeliveryCostKopecks = 350_00,
            });
            db.SaveChanges();
        }

        using (FloraDbContext db = NewDb())
        {
            Client client = db.Clients.Single(c => c.Id == clientId);
            db.Clients.Remove(client);

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }

        using FloraDbContext check = NewDb();
        Assert.NotNull(check.Clients.SingleOrDefault(c => c.Id == clientId));
        Assert.NotNull(check.Flowers.SingleOrDefault(f => f.Id == flowerId));
    }

    [Fact]
    public void Bouquet_WithOrder_CannotBeDeletedByRestrictForeignKey()
    {
        (long flowerId, long clientId) = SeedFlowerAndClient();
        long bouquetId;
        using (FloraDbContext db = NewDb())
        {
            var bouquet = new Bouquet
            {
                Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 1_500_00,
            };
            db.Bouquets.Add(bouquet);
            db.SaveChanges();
            bouquetId = bouquet.Id;

            db.Orders.Add(new Order
            {
                ClientId = clientId,
                BouquetId = bouquetId,
                CreatedOn = new DateOnly(2026, 12, 7),
                ReadyOn = new DateOnly(2026, 12, 8),
                Status = OrderStatus.New,
                DeliveryCostKopecks = 350_00,
            });
            db.SaveChanges();
        }

        using (FloraDbContext db = NewDb())
        {
            Bouquet bouquet = db.Bouquets.Single(b => b.Id == bouquetId);
            db.Bouquets.Remove(bouquet);

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }

        using FloraDbContext check = NewDb();
        Assert.NotNull(check.Bouquets.SingleOrDefault(b => b.Id == bouquetId));
        Assert.NotNull(check.Flowers.SingleOrDefault(f => f.Id == flowerId));
    }

    [Fact]
    public void Bouquet_Delete_CascadesToBouquetItems()
    {
        (long flowerId, _) = SeedFlowerAndSupplier();
        long bouquetId;
        using (FloraDbContext db = NewDb())
        {
            var bouquet = new Bouquet
            {
                Name = "Нежность",
                Kind = BouquetKind.Ready,
                PriceKopecks = 2_500_00,
                Items =
                {
                    new BouquetItem { FlowerId = flowerId, Quantity = 5 },
                    new BouquetItem { FlowerId = flowerId, Quantity = 3 },
                },
            };
            db.Bouquets.Add(bouquet);
            db.SaveChanges();
            bouquetId = bouquet.Id;
        }

        using (FloraDbContext db = NewDb())
        {
            Assert.Equal(2, db.BouquetItems.Count(i => i.BouquetId == bouquetId));

            Bouquet bouquet = db.Bouquets.Single(b => b.Id == bouquetId);
            db.Bouquets.Remove(bouquet);
            db.SaveChanges();
        }

        using FloraDbContext check = NewDb();
        Assert.Null(check.Bouquets.SingleOrDefault(b => b.Id == bouquetId));
        Assert.Equal(0, check.BouquetItems.Count(i => i.BouquetId == bouquetId));
    }

    [Fact]
    public void BouquetKind_AndOrderStatus_AreStoredAsStrings_RawSql()
    {
        long clientId;
        using (FloraDbContext db = NewDb())
        {
            var flower = new Flower
            {
                Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
            };
            var client = new Client { Name = "Иванова Анна" };
            db.Flowers.Add(flower);
            db.Clients.Add(client);
            db.SaveChanges();
            clientId = client.Id;

            db.Bouquets.AddRange(
                new Bouquet
                {
                    Name = "Готовый", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
                },
                new Bouquet
                {
                    Name = "Сборка", Kind = BouquetKind.Custom, PriceKopecks = null,
                });
            db.SaveChanges();

            long readyBouquetId = db.Bouquets.Single(b => b.Name == "Готовый").Id;
            foreach (OrderStatus status in new[]
            {
                OrderStatus.New,
                OrderStatus.InProgress,
                OrderStatus.Ready,
                OrderStatus.Delivered,
                OrderStatus.Cancelled,
            })
            {
                db.Orders.Add(new Order
                {
                    ClientId = clientId,
                    BouquetId = readyBouquetId,
                    CreatedOn = new DateOnly(2026, 12, 7),
                    ReadyOn = new DateOnly(2026, 12, 8),
                    Status = status,
                    DeliveryCostKopecks = 350_00,
                });
            }

            db.SaveChanges();
        }

        using FloraDbContext raw = NewDb();
        Assert.Equal(
            new[] { "ready", "custom" },
            QueryStrings(raw, "SELECT kind FROM bouquets ORDER BY id"));
        Assert.Equal(
            new[] { "new", "in_progress", "ready", "delivered", "cancelled" },
            QueryStrings(raw, "SELECT status FROM orders ORDER BY id"));
    }

    private (long FlowerId, long SupplierId) SeedFlowerAndSupplier()
    {
        using FloraDbContext db = NewDb();
        var flower = new Flower
        {
            Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        };
        var supplier = new Supplier { Name = "Теплица № 1" };
        db.Flowers.Add(flower);
        db.Suppliers.Add(supplier);
        db.SaveChanges();
        return (flower.Id, supplier.Id);
    }

    private (long FlowerId, long ClientId) SeedFlowerAndClient()
    {
        using FloraDbContext db = NewDb();
        var flower = new Flower
        {
            Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        };
        var client = new Client { Name = "Иванова Анна" };
        db.Flowers.Add(flower);
        db.Clients.Add(client);
        db.SaveChanges();
        return (flower.Id, client.Id);
    }

    private static List<string> QueryStrings(FloraDbContext db, string sql)
    {
        var result = new List<string>();
        using var connection = db.Database.GetDbConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }
}
