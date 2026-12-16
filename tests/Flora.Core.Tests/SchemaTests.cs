using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Схема базы: таблицы на месте, CHECK-и и внешние ключи защищают
/// данные на уровне SQLite, а не только в коде.
/// </summary>
public class SchemaTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Database_HasAllTables()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        var tables = new List<string>();
        using var connection = db.Database.GetDbConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            tables.Add(reader.GetString(0));
        }

        foreach (string expected in new[]
        {
            "suppliers", "flowers", "flower_batches", "packaging", "clients",
            "bouquets", "bouquet_items", "orders", "settings",
        })
        {
            Assert.Contains(expected, tables);
        }
    }

    [Fact]
    public void Flower_NegativePrice_IsRejectedByDatabase()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        db.Flowers.Add(new Flower
        {
            Name = "Роза", PriceKopecks = -1, ShelfLifeDays = 5,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void Flower_ZeroShelfLife_IsRejectedByDatabase()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        db.Flowers.Add(new Flower
        {
            Name = "Тюльпан", PriceKopecks = 100, ShelfLifeDays = 0,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void Flower_DuplicateName_IsRejectedByUniqueIndex()
    {
        using (FloraDbContext db = _fixture.Factory.CreateDbContext())
        {
            db.Flowers.Add(new Flower
            {
                Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
            });
            db.SaveChanges();
        }

        using FloraDbContext second = _fixture.Factory.CreateDbContext();
        second.Flowers.Add(new Flower
        {
            Name = "Роза", PriceKopecks = 200_00, ShelfLifeDays = 5,
        });

        Assert.Throws<DbUpdateException>(() => second.SaveChanges());
    }

    [Fact]
    public void Batch_ZeroQuantity_IsRejectedByDatabase()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        var flower = new Flower { Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 10 };
        var supplier = new Supplier { Name = "Теплица № 1" };
        db.Flowers.Add(flower);
        db.Suppliers.Add(supplier);
        db.SaveChanges();

        db.FlowerBatches.Add(new FlowerBatch
        {
            FlowerId = flower.Id, SupplierId = supplier.Id, Quantity = 0, Remaining = 0,
            ArrivedOn = new DateOnly(2026, 12, 1), ExpiresOn = new DateOnly(2026, 12, 11),
            PurchasePriceKopecks = 40_00,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }

    [Fact]
    public void Flower_WithBatch_CannotBeDeletedByDatabaseForeignKey()
    {
        // EF-репозиторий проверяет использование сам, но и схема
        // не даст удалить цветок с историей поступлений.
        long flowerId;
        using (FloraDbContext db = _fixture.Factory.CreateDbContext())
        {
            var flower = new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 };
            var supplier = new Supplier { Name = "Теплица № 1" };
            db.Flowers.Add(flower);
            db.Suppliers.Add(supplier);
            db.SaveChanges();
            db.FlowerBatches.Add(new FlowerBatch
            {
                FlowerId = flower.Id, SupplierId = supplier.Id, Quantity = 10, Remaining = 10,
                ArrivedOn = new DateOnly(2026, 12, 1), ExpiresOn = new DateOnly(2026, 12, 8),
                PurchasePriceKopecks = 70_00,
            });
            db.SaveChanges();
            flowerId = flower.Id;
        }

        using (FloraDbContext db = _fixture.Factory.CreateDbContext())
        {
            Flower flower = db.Flowers.Single(f => f.Id == flowerId);
            db.Flowers.Remove(flower);
            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public void FlowerBatch_RemainingGreaterThanQuantity_IsRejectedByDatabase()
    {
        // Остаток не может превышать поступившее количество:
        // иначе одна партия «рождает» цветы из воздуха.
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        var flower = new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 };
        var supplier = new Supplier { Name = "Теплица № 1" };
        db.Flowers.Add(flower);
        db.Suppliers.Add(supplier);
        db.SaveChanges();

        db.FlowerBatches.Add(new FlowerBatch
        {
            FlowerId = flower.Id, SupplierId = supplier.Id, Quantity = 5, Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 1), ExpiresOn = new DateOnly(2026, 12, 8),
            PurchasePriceKopecks = 70_00,
        });

        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
    }
}
