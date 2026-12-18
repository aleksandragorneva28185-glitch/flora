using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт DemoDataSeeder шага 10: засев только пустой базы, отказы при
/// любом существующем данных и null-аргументах, повторный вызов/сброс,
/// состав демо-магазина, даты от today, остатки после заказов и отчёты.
/// </summary>
public class DemoDataSeederContractTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly DateOnly OtherDay = new(2027, 3, 15);

    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IFlowerRepository Flowers => new EfFlowerRepository(_fixture.Factory);

    private ISupplierRepository Suppliers => new EfSupplierRepository(_fixture.Factory);

    private IPackagingRepository Packaging => new EfPackagingRepository(_fixture.Factory);

    private IClientRepository Clients => new EfClientRepository(_fixture.Factory);

    private IFlowerBatchRepository Batches => new EfFlowerBatchRepository(_fixture.Factory);

    private IBouquetRepository Bouquets => new EfBouquetRepository(_fixture.Factory);

    private IOrderRepository Orders => new EfOrderRepository(_fixture.Factory);

    private bool Seed(DateOnly? today = null) =>
        DemoDataSeeder.SeedIfEmpty(_fixture.Factory, today ?? Today);

    private FloraDbContext NewDb() => _fixture.Factory.CreateDbContext();

    private long[] Snapshot()
    {
        using FloraDbContext db = NewDb();
        return new long[]
        {
            db.Suppliers.Count(),
            db.Flowers.Count(),
            db.FlowerBatches.Count(),
            db.BatchWriteOffs.Count(),
            db.Packagings.Count(),
            db.Clients.Count(),
            db.Bouquets.Count(),
            db.BouquetItems.Count(),
            db.Orders.Count(),
            db.OrderStockUses.Count(),
            db.Settings.Count(),
        };
    }

    private IEnumerable<FlowerBatch> BatchesOf(string flowerName)
    {
        long flowerId = Flowers.ListAll().Single(f => f.Name == flowerName).Id;
        return Batches.ListAll()
            .Where(b => b.FlowerId == flowerId)
            .OrderByDescending(b => b.ArrivedOn)
            .ThenBy(b => b.Id);
    }

    // ---------- Семантика SeedIfEmpty ----------

    [Fact]
    public void SeedIfEmpty_EmptyDatabase_ReturnsTrue()
    {
        Assert.True(Seed());
    }

    [Fact]
    public void SeedIfEmpty_SecondCall_ReturnsFalse()
    {
        Assert.True(Seed());

        Assert.False(Seed());
    }

    [Fact]
    public void SeedIfEmpty_SecondCall_DoesNotChangeAnyRowCounts()
    {
        Assert.True(Seed());
        long[] before = Snapshot();

        Seed();

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void SeedIfEmpty_ExistingSupplierOnly_ReturnsFalseAndAddsNothing()
    {
        Suppliers.Add(new Supplier { Name = "Свой поставщик" });

        Assert.False(Seed());

        Assert.Empty(Flowers.ListAll());
        Assert.Empty(Batches.ListAll());
        Assert.Empty(Bouquets.ListAll());
        Assert.Empty(Orders.ListAll());
    }

    [Fact]
    public void SeedIfEmpty_ExistingFlower_ReturnsFalse()
    {
        Flowers.Add(new Flower { Name = "Свой цветок", PriceKopecks = 100_00, ShelfLifeDays = 7 });

        Assert.False(Seed());
    }

    [Fact]
    public void SeedIfEmpty_ExistingPackaging_ReturnsFalse()
    {
        Packaging.Add(new Packaging { Name = "Своя упаковка", PriceKopecks = 50_00 });

        Assert.False(Seed());
    }

    [Fact]
    public void SeedIfEmpty_ExistingClient_ReturnsFalse()
    {
        Clients.Add(new Client { Name = "Свой клиент" });

        Assert.False(Seed());
    }

    [Fact]
    public void SeedIfEmpty_ExistingBatch_ReturnsFalse()
    {
        using (FloraDbContext db = NewDb())
        {
            var flower = new Flower { Name = "Свой цветок", PriceKopecks = 100_00, ShelfLifeDays = 7 };
            var supplier = new Supplier { Name = "Свой поставщик" };
            db.Flowers.Add(flower);
            db.Suppliers.Add(supplier);
            db.SaveChanges();
            db.FlowerBatches.Add(new FlowerBatch
            {
                FlowerId = flower.Id,
                SupplierId = supplier.Id,
                Quantity = 1,
                Remaining = 1,
                ArrivedOn = Today,
                ExpiresOn = Today,
                PurchasePriceKopecks = 50_00,
            });
            db.SaveChanges();
        }

        Assert.False(Seed());
    }

    [Fact]
    public void SeedIfEmpty_ExistingBouquet_ReturnsFalse()
    {
        Bouquets.Add(new Bouquet
        {
            Name = "Свой букет", Kind = BouquetKind.Ready, PriceKopecks = 100_00,
        });

        Assert.False(Seed());
    }

    [Fact]
    public void SeedIfEmpty_ExistingOrder_ReturnsFalse()
    {
        using (FloraDbContext db = NewDb())
        {
            var client = new Client { Name = "Свой клиент" };
            db.Clients.Add(client);
            db.SaveChanges();
            var bouquet = new Bouquet
            {
                Name = "Свой букет", Kind = BouquetKind.Ready, PriceKopecks = 100_00,
            };
            db.Bouquets.Add(bouquet);
            db.SaveChanges();
            db.Orders.Add(new Order
            {
                ClientId = client.Id,
                BouquetId = bouquet.Id,
                CreatedOn = Today,
                ReadyOn = Today,
                Status = OrderStatus.New,
                TotalKopecks = 100_00,
            });
            db.SaveChanges();
        }

        Assert.False(Seed());
    }

    [Fact]
    public void SeedIfEmpty_NullFactory_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            DemoDataSeeder.SeedIfEmpty((IDbContextFactory<FloraDbContext>)null!, Today));
    }

    [Fact]
    public void SeedIfEmpty_NullRepositoryArgument_ThrowsArgumentNullException()
    {
        Action[] attempts =
        {
            () => DemoDataSeeder.SeedIfEmpty(null!, Suppliers, Packaging, Clients, Batches, Bouquets, Orders, Today),
            () => DemoDataSeeder.SeedIfEmpty(Flowers, null!, Packaging, Clients, Batches, Bouquets, Orders, Today),
            () => DemoDataSeeder.SeedIfEmpty(Flowers, Suppliers, null!, Clients, Batches, Bouquets, Orders, Today),
            () => DemoDataSeeder.SeedIfEmpty(Flowers, Suppliers, Packaging, null!, Batches, Bouquets, Orders, Today),
            () => DemoDataSeeder.SeedIfEmpty(Flowers, Suppliers, Packaging, Clients, null!, Bouquets, Orders, Today),
            () => DemoDataSeeder.SeedIfEmpty(Flowers, Suppliers, Packaging, Clients, Batches, null!, Orders, Today),
            () => DemoDataSeeder.SeedIfEmpty(Flowers, Suppliers, Packaging, Clients, Batches, Bouquets, null!, Today),
        };

        for (int i = 0; i < attempts.Length; i++)
        {
            Assert.Throws<ArgumentNullException>(attempts[i]);
        }
    }

    [Fact]
    public void SeedIfEmpty_RepositoryOverload_OnEmptyDatabase_ReturnsTrueAndFills()
    {
        bool seeded = DemoDataSeeder.SeedIfEmpty(
            Flowers, Suppliers, Packaging, Clients, Batches, Bouquets, Orders, Today);

        Assert.True(seeded);
        Assert.Equal(6, Flowers.ListAll().Count);
    }

    [Fact]
    public void SeedIfEmpty_AfterFullReset_ReturnsTrueAndRestoresSameData()
    {
        Assert.True(Seed());
        long[] before = Snapshot();
        new EfDataResetRepository(_fixture.Factory).ResetAll();

        Assert.True(Seed());

        Assert.Equal(before, Snapshot());
    }

    // ---------- Справочники ----------

    [Fact]
    public void SeedIfEmpty_Suppliers_AreThreeExpectedNames()
    {
        Seed();

        Assert.Equal(
            new[] { "Импорт-Флора", "Теплица «Розарий»", "Цветочная база «Весна»" },
            Suppliers.ListAll().Select(s => s.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void SeedIfEmpty_Flowers_AreSixWithExpectedPricesAndShelfLife()
    {
        Seed();

        Dictionary<string, (long Price, int Days)> expected = new()
        {
            ["Роза"] = (150_00, 7),
            ["Хризантема"] = (80_00, 5),
            ["Тюльпан"] = (90_00, 4),
            ["Гербера"] = (70_00, 6),
            ["Лилия"] = (180_00, 5),
            ["Гипсофила"] = (60_00, 10),
        };
        List<Flower> flowers = Flowers.ListAll().ToList();

        Assert.Equal(6, flowers.Count);
        foreach (Flower flower in flowers)
        {
            Assert.True(expected.ContainsKey(flower.Name), $"Лишний цветок: {flower.Name}");
            Assert.Equal(expected[flower.Name].Price, flower.PriceKopecks);
            Assert.Equal(expected[flower.Name].Days, flower.ShelfLifeDays);
            Assert.True(flower.PriceKopecks > 0);
            Assert.True(flower.ShelfLifeDays > 0);
        }
    }

    [Fact]
    public void SeedIfEmpty_Packaging_AreThreeExpectedWithPrices()
    {
        Seed();

        Dictionary<string, long> actual = Packaging.ListAll().ToDictionary(p => p.Name, p => p.PriceKopecks);

        Assert.Equal(3, actual.Count);
        Assert.Equal(120_00, actual["Крафт"]);
        Assert.Equal(60_00, actual["Плёнка"]);
        Assert.Equal(250_00, actual["Коробка подарочная"]);
    }

    [Fact]
    public void SeedIfEmpty_Clients_AreFourExpectedNames()
    {
        Seed();

        Assert.Equal(
            new[] { "Иванова Анна", "Кузнецов Дмитрий", "Петров Иван", "Смирнова Елена" },
            Clients.ListAll().Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
    }

    // ---------- Партии ----------

    [Fact]
    public void SeedIfEmpty_Batches_AreEleven()
    {
        Seed();

        Assert.Equal(11, Batches.ListAll().Count);
    }

    [Fact]
    public void SeedIfEmpty_Batches_ExpiresOnIsArrivedPlusShelfLifeMinusOne()
    {
        Seed();
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);

        foreach (FlowerBatch batch in Batches.ListAll())
        {
            Flower flower = flowers[batch.FlowerId];
            Assert.Equal(
                batch.ArrivedOn.AddDays(flower.ShelfLifeDays - 1),
                batch.ExpiresOn);
        }
    }

    [Fact]
    public void SeedIfEmpty_Batches_RemainingsWithinQuantities_AndPurchasePricesPositive()
    {
        Seed();

        Assert.All(Batches.ListAll(), batch =>
        {
            Assert.True(batch.Remaining >= 0 && batch.Remaining <= batch.Quantity);
            Assert.True(batch.PurchasePriceKopecks > 0);
        });
    }

    [Fact]
    public void SeedIfEmpty_RoseBatches_MatchContract()
    {
        Seed();

        var actual = BatchesOf("Роза")
            .Select(b => (b.ArrivedOn, b.ExpiresOn, b.Quantity, b.Remaining))
            .ToArray();

        Assert.Equal(new[]
        {
            (new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 22), 25, 20),
            (new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 20), 12, 10),
            (new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 19), 15, 0),
            (new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 15), 6, 3),
        }, actual);
    }

    [Fact]
    public void SeedIfEmpty_ChrysanthemumBatches_MatchContract()
    {
        Seed();

        var actual = BatchesOf("Хризантема")
            .Select(b => (b.ArrivedOn, b.ExpiresOn, b.Quantity, b.Remaining))
            .ToArray();

        Assert.Equal(new[]
        {
            (new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 21), 30, 23),
            (new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 18), 10, 0),
        }, actual);
    }

    [Fact]
    public void SeedIfEmpty_TulipBatches_MatchContract()
    {
        Seed();

        var actual = BatchesOf("Тюльпан")
            .Select(b => (b.ArrivedOn, b.ExpiresOn, b.Quantity, b.Remaining))
            .ToArray();

        Assert.Equal(new[]
        {
            (new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 20), 40, 36),
            (new DateOnly(2026, 12, 16), new DateOnly(2026, 12, 19), 20, 12),
        }, actual);
    }

    [Fact]
    public void SeedIfEmpty_GerberaBatch_MatchesContract()
    {
        Seed();

        var actual = BatchesOf("Гербера")
            .Select(b => (b.ArrivedOn, b.ExpiresOn, b.Quantity, b.Remaining))
            .ToArray();

        Assert.Equal(new[]
        {
            (new DateOnly(2026, 12, 17), new DateOnly(2026, 12, 22), 18, 15),
        }, actual);
    }

    [Fact]
    public void SeedIfEmpty_LilyBatch_MatchesContract()
    {
        Seed();

        var actual = BatchesOf("Лилия")
            .Select(b => (b.ArrivedOn, b.ExpiresOn, b.Quantity, b.Remaining))
            .ToArray();

        Assert.Equal(new[]
        {
            (new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 18), 8, 6),
        }, actual);
    }

    [Fact]
    public void SeedIfEmpty_GypsophilaBatch_MatchesContract()
    {
        Seed();

        var actual = BatchesOf("Гипсофила")
            .Select(b => (b.ArrivedOn, b.ExpiresOn, b.Quantity, b.Remaining))
            .ToArray();

        Assert.Equal(new[]
        {
            (new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 27), 25, 22),
        }, actual);
    }

    // ---------- Букеты ----------

    [Fact]
    public void SeedIfEmpty_Bouquets_AreFourWithThreeReadyOneCustom()
    {
        Seed();

        IReadOnlyList<Bouquet> bouquets = Bouquets.ListAll();
        Assert.Equal(4, bouquets.Count);
        Assert.Equal(3, bouquets.Count(b => b.Kind == BouquetKind.Ready));
        Assert.Single(bouquets, b => b.Kind == BouquetKind.Custom);
    }

    [Fact]
    public void SeedIfEmpty_ReadyBouquets_MatchNamesAndPrices()
    {
        Seed();

        Dictionary<string, long> actual = Bouquets.ListAll()
            .Where(b => b.Kind == BouquetKind.Ready)
            .ToDictionary(b => b.Name, b => b.PriceKopecks ?? -1);

        Assert.Equal(3, actual.Count);
        Assert.Equal(2_500_00, actual["Нежность"]);
        Assert.Equal(1_900_00, actual["Весенний"]);
        Assert.Equal(1_350_00, actual["Солнечный"]);
    }

    [Fact]
    public void SeedIfEmpty_AllBouquets_HavePackagingAndNonEmptyComposition()
    {
        Seed();

        Assert.All(Bouquets.ListAll(), b =>
        {
            Assert.NotNull(b.PackagingId);
            Assert.NotEmpty(b.Items);
        });
    }

    [Fact]
    public void SeedIfEmpty_CustomBouquet_HasNullPriceAndExpectedComposition()
    {
        Seed();
        Dictionary<long, string> flowers = Flowers.ListAll().ToDictionary(f => f.Id, f => f.Name);
        Bouquet custom = Assert.Single(Bouquets.ListAll(), b => b.Kind == BouquetKind.Custom);

        Assert.Equal("Сборка на заказ", custom.Name);
        Assert.Null(custom.PriceKopecks);
        Assert.Equal(2, custom.Items.Count);
        Assert.Contains(custom.Items, i => flowers[i.FlowerId] == "Роза" && i.Quantity == 3);
        Assert.Contains(custom.Items, i => flowers[i.FlowerId] == "Гербера" && i.Quantity == 2);
    }

    // ---------- Заказы ----------

    [Fact]
    public void SeedIfEmpty_Orders_SixWithExpectedStatusDistribution()
    {
        Seed();

        IReadOnlyList<Order> orders = Orders.ListAll();
        Assert.Equal(6, orders.Count);
        Assert.Single(orders, o => o.Status == OrderStatus.Delivered);
        Assert.Single(orders, o => o.Status == OrderStatus.InProgress);
        Assert.Single(orders, o => o.Status == OrderStatus.Ready);
        Assert.Single(orders, o => o.Status == OrderStatus.Cancelled);
        Assert.Equal(2, orders.Count(o => o.Status == OrderStatus.New));
    }

    [Fact]
    public void SeedIfEmpty_DeliveredOrder_ClientBouquetAndDatesMatchContract()
    {
        Seed();
        Order delivered = Assert.Single(Orders.ListAll(), o => o.Status == OrderStatus.Delivered);

        Assert.Equal("Иванова Анна", delivered.Client!.Name);
        Assert.Equal("Нежность", delivered.Bouquet!.Name);
        Assert.Equal(Today.AddDays(-6), delivered.CreatedOn);
        Assert.Equal(Today.AddDays(-5), delivered.ReadyOn);
    }

    [Fact]
    public void SeedIfEmpty_DeliveredOrder_DeliveryAndTotalMatchContract()
    {
        Seed();
        Order delivered = Assert.Single(Orders.ListAll(), o => o.Status == OrderStatus.Delivered);

        Assert.True(delivered.DeliveryNeeded);
        Assert.Equal("ул. Ленина, 12, кв. 5", delivered.Address);
        Assert.Equal(Today.AddDays(-5), delivered.DeliveryDate);
        Assert.Equal(350_00, delivered.DeliveryCostKopecks);
        Assert.Equal(2_850_00, delivered.TotalKopecks);
    }

    [Fact]
    public void SeedIfEmpty_ReadyOrder_ClientBouquetNoDeliveryAndTotalMatchContract()
    {
        Seed();
        Order ready = Assert.Single(Orders.ListAll(), o => o.Status == OrderStatus.Ready);

        Assert.Equal("Петров Иван", ready.Client!.Name);
        Assert.Equal("Нежность", ready.Bouquet!.Name);
        Assert.False(ready.DeliveryNeeded);
        Assert.Equal(2_500_00, ready.TotalKopecks);
    }

    [Fact]
    public void SeedIfEmpty_InProgressOrder_ClientCustomBouquetDeliveryAndTotalMatchContract()
    {
        Seed();
        Order inProgress = Assert.Single(Orders.ListAll(), o => o.Status == OrderStatus.InProgress);

        Assert.Equal("Смирнова Елена", inProgress.Client!.Name);
        Assert.Equal("Сборка на заказ", inProgress.Bouquet!.Name);
        Assert.Equal(BouquetKind.Custom, inProgress.Bouquet.Kind);
        Assert.True(inProgress.DeliveryNeeded);
        Assert.False(string.IsNullOrWhiteSpace(inProgress.Address));
        Assert.Equal(400_00, inProgress.DeliveryCostKopecks);
        Assert.Equal(1_110_00, inProgress.TotalKopecks);
    }

    [Fact]
    public void SeedIfEmpty_OverdueNewOrder_MatchesContract()
    {
        Seed();
        Order overdue = Assert.Single(
            Orders.ListAll(),
            o => o.Status == OrderStatus.New && OrderEngine.IsOverdue(o.Status, o.ReadyOn, Today));

        Assert.Equal("Кузнецов Дмитрий", overdue.Client!.Name);
        Assert.Equal("Весенний", overdue.Bouquet!.Name);
        Assert.Equal(Today.AddDays(-1), overdue.ReadyOn);
        Assert.Equal(1_900_00, overdue.TotalKopecks);
    }

    [Fact]
    public void SeedIfEmpty_OnTimeNewOrder_MatchesContract()
    {
        Seed();
        Order onTime = Assert.Single(
            Orders.ListAll(),
            o => o.Status == OrderStatus.New && !OrderEngine.IsOverdue(o.Status, o.ReadyOn, Today));

        Assert.Equal("Иванова Анна", onTime.Client!.Name);
        Assert.Equal("Солнечный", onTime.Bouquet!.Name);
        Assert.Equal(Today.AddDays(3), onTime.ReadyOn);
        Assert.Equal(1_350_00, onTime.TotalKopecks);
    }

    [Fact]
    public void SeedIfEmpty_CancelledOrder_MatchesContract()
    {
        Seed();
        Order cancelled = Assert.Single(Orders.ListAll(), o => o.Status == OrderStatus.Cancelled);

        Assert.Equal("Весенний", cancelled.Bouquet!.Name);
        Assert.Equal(1_900_00, cancelled.TotalKopecks);
    }

    [Fact]
    public void SeedIfEmpty_AllOrders_TotalMatchesOrderEngineTotalKopecks()
    {
        Seed();
        Dictionary<long, Bouquet> bouquets = Bouquets.ListAll().ToDictionary(b => b.Id);

        foreach (Order order in Orders.ListAll())
        {
            Bouquet bouquet = bouquets[order.BouquetId];
            long bouquetPrice = bouquet.Kind == BouquetKind.Ready
                ? bouquet.PriceKopecks!.Value
                : 710_00;
            long? expected = OrderEngine.TotalKopecks(
                bouquetPrice, order.DeliveryNeeded, order.DeliveryCostKopecks);
            Assert.Equal(expected, order.TotalKopecks);
        }
    }

    // ---------- Остатки после заказов ----------

    [Fact]
    public void SeedIfEmpty_OrderStockUses_AreNotEmpty()
    {
        Seed();

        using FloraDbContext db = NewDb();
        Assert.NotEmpty(db.OrderStockUses.ToList());
    }

    [Fact]
    public void SeedIfEmpty_RoseRemainingTotal_Is33()
    {
        Seed();
        long roseId = Flowers.ListAll().Single(f => f.Name == "Роза").Id;

        Assert.Equal(33, Batches.ListAll().Where(b => b.FlowerId == roseId).Sum(b => b.Remaining));
    }

    [Fact]
    public void SeedIfEmpty_ChrysanthemumRemainingTotal_Is23()
    {
        Seed();
        long chrysId = Flowers.ListAll().Single(f => f.Name == "Хризантема").Id;

        Assert.Equal(23, Batches.ListAll().Where(b => b.FlowerId == chrysId).Sum(b => b.Remaining));
    }

    [Fact]
    public void SeedIfEmpty_ExpiredRoseBatch_RemainingStays3()
    {
        Seed();

        Assert.Equal(3, BatchesOf("Роза").Single(b => b.ExpiresOn < Today).Remaining);
    }

    [Fact]
    public void SeedIfEmpty_DiscountedRoseBatch_RemainingIsZero()
    {
        Seed();

        Assert.Equal(0, BatchesOf("Роза").Single(b => b.ExpiresOn == Today.AddDays(1)).Remaining);
    }

    [Fact]
    public void SeedIfEmpty_DiscountedChrysanthemumBatch_RemainingIsZero()
    {
        Seed();

        Assert.Equal(0, BatchesOf("Хризантема").Single(b => b.ExpiresOn == Today).Remaining);
    }

    // ---------- Отчёты ----------

    [Fact]
    public void SeedIfEmpty_ShelfReport_HasNineRowsWithExpectedStatusDistribution()
    {
        Seed();
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);
        IReadOnlyList<ShelfReportRow> rows = ReportEngine.ShelfReport(
            Batches.ListAll(), flowers, Today, ShelfPolicy.Default);

        Assert.Equal(9, rows.Count);
        Assert.Equal(4, rows.Count(r => r.Status == ShelfStatus.Fresh));
        Assert.Equal(2, rows.Count(r => r.Status == ShelfStatus.ExpiringSoon));
        Assert.Equal(2, rows.Count(r => r.Status == ShelfStatus.Discounted));
        Assert.Equal(1, rows.Count(r => r.Status == ShelfStatus.Expired));
    }

    [Fact]
    public void SeedIfEmpty_ShelfReport_ExpiredRowHasZeroFinalPriceAndLineTotal()
    {
        Seed();
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);
        ShelfReportRow expired = Assert.Single(
            ReportEngine.ShelfReport(Batches.ListAll(), flowers, Today, ShelfPolicy.Default),
            r => r.Status == ShelfStatus.Expired);

        Assert.Equal(0, expired.FinalPriceKopecks);
        Assert.Equal(0, expired.LineTotalKopecks);
    }

    [Fact]
    public void SeedIfEmpty_ShelfReport_LineTotalSumIs13678_00()
    {
        Seed();
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);
        IReadOnlyList<ShelfReportRow> rows = ReportEngine.ShelfReport(
            Batches.ListAll(), flowers, Today, ShelfPolicy.Default);

        Assert.Equal(13_678_00, rows.Sum(r => r.LineTotalKopecks));
    }

    [Fact]
    public void SeedIfEmpty_StockReport_HasNineRowsAndExpectedTotals()
    {
        Seed();
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);
        IReadOnlyList<StockReportRow> rows = ReportEngine.StockReport(Batches.ListAll(), flowers);

        Assert.Equal(9, rows.Count);
        Assert.Equal(8_725_00, rows.Sum(r => r.PurchaseValueKopecks));
        Assert.Equal(14_560_00, rows.Sum(r => r.SellingValueKopecks));
    }

    [Fact]
    public void SeedIfEmpty_SalesReport_Last30Days_OneDeliveredOrder2850()
    {
        Seed();
        SalesReport report = ReportEngine.SalesReport(
            Orders.ListAll(), Today.AddDays(-30), Today);

        Assert.Equal(1, report.OrderCount);
        Assert.Equal(1, report.BouquetCount);
        Assert.Equal(2_850_00, report.TotalKopecks);
        Assert.Equal(2_850_00, report.AverageCheckKopecks);
    }

    // ---------- Сдвиг даты ----------

    [Fact]
    public void SeedIfEmpty_OtherDate_RetainsSameStructureCounts()
    {
        Assert.True(Seed(OtherDay));

        Assert.Equal(3, Suppliers.ListAll().Count);
        Assert.Equal(6, Flowers.ListAll().Count);
        Assert.Equal(3, Packaging.ListAll().Count);
        Assert.Equal(4, Clients.ListAll().Count);
        Assert.Equal(11, Batches.ListAll().Count);
        Assert.Equal(4, Bouquets.ListAll().Count);
        Assert.Equal(6, Orders.ListAll().Count);
    }

    [Fact]
    public void SeedIfEmpty_OtherDate_AllBatchesArrivedNotFuture_AndExpiryFormulaHolds()
    {
        Seed(OtherDay);
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);

        foreach (FlowerBatch batch in Batches.ListAll())
        {
            Assert.True(batch.ArrivedOn <= OtherDay);
            Assert.Equal(
                batch.ArrivedOn.AddDays(flowers[batch.FlowerId].ShelfLifeDays - 1),
                batch.ExpiresOn);
        }
    }

    [Fact]
    public void SeedIfEmpty_OtherDate_ShelfReportHasAllFourStatuses()
    {
        Seed(OtherDay);
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);
        IReadOnlyList<ShelfReportRow> rows = ReportEngine.ShelfReport(
            Batches.ListAll(), flowers, OtherDay, ShelfPolicy.Default);

        Assert.Contains(rows, r => r.Status == ShelfStatus.Fresh);
        Assert.Contains(rows, r => r.Status == ShelfStatus.ExpiringSoon);
        Assert.Contains(rows, r => r.Status == ShelfStatus.Discounted);
        Assert.Contains(rows, r => r.Status == ShelfStatus.Expired);
    }

    [Fact]
    public void SeedIfEmpty_OtherDate_OverdueReadyOnYesterday_AndDeliveredDeliveryTodayMinus5()
    {
        Seed(OtherDay);
        Order overdue = Orders.ListAll().Single(
            o => o.Status == OrderStatus.New && OrderEngine.IsOverdue(o.Status, o.ReadyOn, OtherDay));
        Order delivered = Orders.ListAll().Single(o => o.Status == OrderStatus.Delivered);

        Assert.Equal(OtherDay.AddDays(-1), overdue.ReadyOn);
        Assert.Equal(OtherDay.AddDays(-5), delivered.DeliveryDate);
    }

    [Fact]
    public void SeedIfEmpty_OtherDate_DeliveredAndInProgressTotalsStayTheSame()
    {
        Seed(OtherDay);
        Order delivered = Orders.ListAll().Single(o => o.Status == OrderStatus.Delivered);
        Order inProgress = Orders.ListAll().Single(o => o.Status == OrderStatus.InProgress);

        Assert.Equal(2_850_00, delivered.TotalKopecks);
        Assert.Equal(1_110_00, inProgress.TotalKopecks);
    }
}
