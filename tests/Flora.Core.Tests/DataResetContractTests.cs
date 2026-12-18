using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт полного удаления данных шага 9: ResetAll очищает все
/// таблицы, включая настройки, не ломает схему/историю миграций,
/// работает на пустой базе и возвращает политику к умолчаниям.
/// </summary>
public class DataResetContractTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IDataResetRepository Reset => new EfDataResetRepository(_fixture.Factory);

    private FloraDbContext NewDb() => _fixture.Factory.CreateDbContext();

    private void SeedEverything()
    {
        using FloraDbContext db = NewDb();
        var supplier = new Supplier { Name = "Теплица № 1", Phone = "+7 900 000-00-01" };
        var flower = new Flower
        {
            Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        };
        var packaging = new Packaging
        {
            Name = "Крафт", PriceKopecks = 120_00, Supplier = supplier,
        };
        var client = new Client { Name = "Иванова Анна", Phone = "+7 900 000-00-02" };
        db.AddRange(supplier, flower, packaging, client);
        db.SaveChanges();

        var batch = new FlowerBatch
        {
            FlowerId = flower.Id,
            SupplierId = supplier.Id,
            Quantity = 10,
            Remaining = 7,
            ArrivedOn = new DateOnly(2026, 12, 14),
            ExpiresOn = new DateOnly(2026, 12, 20),
            PurchasePriceKopecks = 90_00,
        };
        db.FlowerBatches.Add(batch);
        db.SaveChanges();

        var bouquet = new Bouquet
        {
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            PackagingId = packaging.Id,
            Items = { new BouquetItem { FlowerId = flower.Id, Quantity = 3 } },
        };
        db.Bouquets.Add(bouquet);
        db.SaveChanges();

        var order = new Order
        {
            ClientId = client.Id,
            BouquetId = bouquet.Id,
            CreatedOn = new DateOnly(2026, 12, 18),
            ReadyOn = new DateOnly(2026, 12, 20),
            Status = OrderStatus.Ready,
            TotalKopecks = 360_00,
        };
        db.Orders.Add(order);
        db.SaveChanges();

        db.BatchWriteOffs.Add(new BatchWriteOff
        {
            BatchId = batch.Id,
            Quantity = 3,
            Reason = "Бой",
            Date = new DateOnly(2026, 12, 18),
        });
        db.OrderStockUses.Add(new OrderStockUse
        {
            OrderId = order.Id,
            BatchId = batch.Id,
            Quantity = 3,
        });
        db.Settings.Add(new Setting { Key = SettingsKeys.WarningDays, Value = "5" });
        db.SaveChanges();
    }

    [Fact]
    public void ResetAll_ClearsEveryTable()
    {
        SeedEverything();

        Reset.ResetAll();

        using FloraDbContext db = NewDb();
        Assert.Empty(db.OrderStockUses.ToList());
        Assert.Empty(db.Orders.ToList());
        Assert.Empty(db.BouquetItems.ToList());
        Assert.Empty(db.Bouquets.ToList());
        Assert.Empty(db.BatchWriteOffs.ToList());
        Assert.Empty(db.FlowerBatches.ToList());
        Assert.Empty(db.Packagings.ToList());
        Assert.Empty(db.Flowers.ToList());
        Assert.Empty(db.Suppliers.ToList());
        Assert.Empty(db.Clients.ToList());
        Assert.Empty(db.Settings.ToList());
    }

    [Fact]
    public void ResetAll_OnEmptyDatabase_DoesNotThrow()
    {
        Reset.ResetAll();

        using FloraDbContext db = NewDb();
        Assert.Empty(db.Clients.ToList());
        Assert.Empty(db.Settings.ToList());
    }

    [Fact]
    public void ResetAll_DeletesSettings_SoPolicyFallsBackToDefaults()
    {
        using (FloraDbContext db = NewDb())
        {
            db.Settings.Add(new Setting { Key = SettingsKeys.WarningDays, Value = "10" });
            db.Settings.Add(new Setting { Key = SettingsKeys.DiscountDays, Value = "5" });
            db.Settings.Add(new Setting { Key = SettingsKeys.DiscountPercent, Value = "35" });
            db.SaveChanges();
        }

        var settings = new EfSettingsRepository(_fixture.Factory);
        Assert.NotEqual(ShelfPolicy.Default, ShelfPolicy.From(settings));

        Reset.ResetAll();

        Assert.Null(settings.Get(SettingsKeys.WarningDays));
        Assert.Equal(ShelfPolicy.Default, ShelfPolicy.From(settings));
    }

    [Fact]
    public void ResetAll_KeepsSchemaAndMigrationHistory_AndDatabaseAcceptsNewRows()
    {
        Reset.ResetAll();

        using (FloraDbContext db = NewDb())
        {
            List<string> tables = QueryStrings(
                db, "SELECT name FROM sqlite_master WHERE type = 'table'");
            Assert.Contains("__EFMigrationsHistory", tables);
            foreach (string expected in new[]
            {
                "suppliers", "flowers", "flower_batches", "batch_write_offs",
                "packaging", "clients", "bouquets", "bouquet_items", "orders",
                "order_stock_uses", "settings",
            })
            {
                Assert.Contains(expected, tables);
            }

            List<string[]> history = QueryRows(
                db, "SELECT MigrationId FROM __EFMigrationsHistory");
            Assert.NotEmpty(history);

            db.Clients.Add(new Client { Name = "Новый клиент" });
            db.SaveChanges();
            Assert.Equal("Новый клиент", Assert.Single(db.Clients.ToList()).Name);
        }
    }

    private static List<string> QueryStrings(FloraDbContext db, string sql) =>
        QueryRows(db, sql).Select(r => r[0]).ToList();

    private static List<string[]> QueryRows(FloraDbContext db, string sql)
    {
        var rows = new List<string[]>();
        using var connection = db.Database.GetDbConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            string[] values = new string[reader.FieldCount];
            for (int i = 0; i < reader.FieldCount; i++)
            {
                values[i] = reader.IsDBNull(i)
                    ? string.Empty
                    : reader.GetValue(i)?.ToString() ?? string.Empty;
            }

            rows.Add(values);
        }

        return rows;
    }
}
