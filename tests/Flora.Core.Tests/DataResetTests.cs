using Flora.Core.Data;
using Flora.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Полное удаление данных (ФТ-7.4): ResetAll очищает все таблицы
/// в порядке зависимостей одной транзакцией; база остаётся рабочей.
/// </summary>
public class DataResetTests : IDisposable
{
    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private void SeedEverything()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        var supplier = new Supplier { Name = "Теплица № 1", Phone = "+7 913 000-00-01" };
        var flower = new Flower { Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 };
        var packaging = new Packaging { Name = "Крафт", PriceKopecks = 120_00, Supplier = supplier };
        var client = new Client { Name = "Иванова Анна", Phone = "+7 913 000-00-02" };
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
        db.BatchWriteOffs.Add(new BatchWriteOff
        {
            BatchId = batch.Id,
            Quantity = 3,
            Reason = "Бой",
            Date = new DateOnly(2026, 12, 18),
        });
        db.Settings.Add(new Setting { Key = SettingsKeys.WarningDays, Value = "5" });
        db.SaveChanges();

        db.OrderStockUses.Add(new OrderStockUse { OrderId = order.Id, BatchId = batch.Id, Quantity = 3 });
        db.SaveChanges();
    }

    private int CountAll()
    {
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        return db.OrderStockUses.Count()
            + db.Orders.Count()
            + db.BouquetItems.Count()
            + db.Bouquets.Count()
            + db.BatchWriteOffs.Count()
            + db.FlowerBatches.Count()
            + db.Packagings.Count()
            + db.Flowers.Count()
            + db.Suppliers.Count()
            + db.Clients.Count()
            + db.Settings.Count();
    }

    [Fact]
    public void ResetAll_DeletesEveryTable_AndLeavesWorkingDatabase()
    {
        SeedEverything();
        Assert.True(CountAll() >= 11);

        new EfDataResetRepository(_fixture.Factory).ResetAll();

        Assert.Equal(0, CountAll());

        // База остаётся рабочей: после удаления можно снова писать.
        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        db.Clients.Add(new Client { Name = "Новый клиент" });
        db.SaveChanges();
        Assert.Equal("Новый клиент", Assert.Single(db.Clients.ToList()).Name);
    }

    [Fact]
    public void ResetAll_OnEmptyDatabase_DoesNotThrow()
    {
        new EfDataResetRepository(_fixture.Factory).ResetAll();

        Assert.Equal(0, CountAll());
    }

    [Fact]
    public void ResetAll_DeletesSettings_SoPolicyFallsBackToDefaults()
    {
        using (FloraDbContext db = _fixture.Factory.CreateDbContext())
        {
            db.Settings.Add(new Setting { Key = SettingsKeys.WarningDays, Value = "10" });
            db.SaveChanges();
        }

        var settings = new EfSettingsRepository(_fixture.Factory);
        Assert.Equal("10", settings.Get(SettingsKeys.WarningDays));

        new EfDataResetRepository(_fixture.Factory).ResetAll();

        Assert.Null(settings.Get(SettingsKeys.WarningDays));
        Assert.Equal(Flora.Core.Engines.ShelfPolicy.Default, Flora.Core.Engines.ShelfPolicy.From(settings));
    }
}
