using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Демо-данные (ФТ-8, --demo): пустая база заполняется магазином —
/// справочники, партии всех статусов срока, букеты готовые и «в сборке»,
/// заказы с доставкой во всех статусах и просроченный; даты считаются
/// от today; повторный запуск ничего не дублирует; после полного удаления
/// данных демо-магазин снова заполняется.
/// </summary>
public class DemoDataSeederTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    private readonly DatabaseFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private IFlowerRepository Flowers => new EfFlowerRepository(_fixture.Factory);

    private ISupplierRepository Suppliers => new EfSupplierRepository(_fixture.Factory);

    private IPackagingRepository Packaging => new EfPackagingRepository(_fixture.Factory);

    private IClientRepository Clients => new EfClientRepository(_fixture.Factory);

    private IFlowerBatchRepository Batches => new EfFlowerBatchRepository(_fixture.Factory);

    private IBouquetRepository Bouquets => new EfBouquetRepository(_fixture.Factory);

    private IOrderRepository Orders => new EfOrderRepository(_fixture.Factory);

    private bool Seed(DateOnly today) => DemoDataSeeder.SeedIfEmpty(_fixture.Factory, today);

    [Fact]
    public void SeedIfEmpty_OnEmptyDatabase_ReturnsTrue_AndFillsAllCatalogs()
    {
        Assert.True(Seed(Today));

        Assert.Equal(3, Suppliers.ListAll().Count);
        Assert.Equal(6, Flowers.ListAll().Count);
        Assert.Equal(3, Packaging.ListAll().Count);
        Assert.Equal(4, Clients.ListAll().Count);
        Assert.Equal(11, Batches.ListAll().Count);
        Assert.Equal(6, Orders.ListAll().Count);

        Flower[] flowers = Flowers.ListAll().ToArray();
        Assert.All(flowers, f => Assert.True(f.PriceKopecks > 0));
        Assert.All(flowers, f => Assert.True(f.ShelfLifeDays > 0));
        Flower rose = flowers.Single(f => f.Name == "Роза");
        Assert.Equal(150_00, rose.PriceKopecks);
        Assert.Equal(7, rose.ShelfLifeDays);

        IReadOnlyList<Bouquet> bouquets = Bouquets.ListAll();
        Assert.Equal(4, bouquets.Count);
        Assert.Equal(3, bouquets.Count(b => b.Kind == BouquetKind.Ready));
        Assert.Equal(3, bouquets.Count(b => b.Kind == BouquetKind.Ready && b.PriceKopecks > 0));
        Assert.All(bouquets, b => Assert.NotEmpty(b.Items));
        Assert.All(bouquets, b => Assert.NotNull(b.PackagingId));
        Bouquet custom = Assert.Single(bouquets, b => b.Kind == BouquetKind.Custom);
        Assert.Equal("Сборка на заказ", custom.Name);
        Assert.Null(custom.PriceKopecks);
        Assert.Equal(2, custom.Items.Count);
    }

    [Fact]
    public void SeedIfEmpty_BatchesHaveAllShelfStatuses_RelativeToToday()
    {
        Assert.True(Seed(Today));

        List<FlowerBatch> batches = Batches.ListAll().ToList();
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);
        IReadOnlyList<ShelfReportRow> rows =
            ReportEngine.ShelfReport(batches, flowers, Today, ShelfPolicy.Default);

        Assert.Contains(rows, r => r.Status == ShelfStatus.Fresh);
        Assert.Contains(rows, r => r.Status == ShelfStatus.ExpiringSoon);
        Assert.Contains(rows, r => r.Status == ShelfStatus.Discounted && r.FinalPriceKopecks == 144_00);
        Assert.Contains(rows, r => r.Status == ShelfStatus.Discounted && r.FinalPriceKopecks == 72_00);
        Assert.Contains(rows, r => r.Status == ShelfStatus.Expired);

        // Завядшая партия — в прошлом и с ненулевым остатком (есть что списать):
        // роза поступила 09.12 на 7 дней → «годен до» 15.12.
        FlowerBatch expired = Assert.Single(
            batches, b => b.ExpiresOn < Today && b.Remaining > 0);
        Assert.Equal(new DateOnly(2026, 12, 15), expired.ExpiresOn);

        // Уценённая роза (остаток срока 2 дня, «годен до» — завтра) списана
        // в готовые заказы целиком; уценённая лилия («годен до» — сегодня) — с остатком.
        long roseId = flowers.Values.Single(f => f.Name == "Роза").Id;
        FlowerBatch discountedRose = batches.Single(
            b => b.FlowerId == roseId && b.ExpiresOn == Today.AddDays(1));
        Assert.Equal(0, discountedRose.Remaining);
        long lilyId = flowers.Values.Single(f => f.Name == "Лилия").Id;
        FlowerBatch discountedLily = batches.Single(
            b => b.FlowerId == lilyId && b.ExpiresOn == Today);
        Assert.Equal(6, discountedLily.Remaining);
    }

    [Fact]
    public void SeedIfEmpty_IsRelativeToGivenToday_NotFixedDate()
    {
        var otherDay = new DateOnly(2027, 3, 15);

        Assert.True(Seed(otherDay));

        List<FlowerBatch> batches = Batches.ListAll().ToList();
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);
        IReadOnlyList<ShelfReportRow> rows =
            ReportEngine.ShelfReport(batches, flowers, otherDay, ShelfPolicy.Default);

        Assert.Contains(rows, r => r.Status == ShelfStatus.Fresh);
        Assert.Contains(rows, r => r.Status == ShelfStatus.ExpiringSoon);
        Assert.Contains(rows, r => r.Status == ShelfStatus.Discounted);
        Assert.Contains(rows, r => r.Status == ShelfStatus.Expired);
        Assert.All(batches, b => Assert.True(b.ArrivedOn <= otherDay));

        // Заказы тоже привязаны к new today: просроченный — вчера, доставленный — на прошлой неделе.
        IReadOnlyList<Order> orders = Orders.ListAll();
        Assert.Contains(orders, o => o.ReadyOn == otherDay.AddDays(-1) && o.Status == OrderStatus.New);
        Order delivered = Assert.Single(orders, o => o.Status == OrderStatus.Delivered);
        Assert.Equal(otherDay.AddDays(-5), delivered.DeliveryDate);
    }

    [Fact]
    public void SeedIfEmpty_CreatesOrdersInAllStatuses_WithDeliveryAndOverdue()
    {
        Assert.True(Seed(Today));

        IReadOnlyList<Order> orders = Orders.ListAll();
        Assert.Equal(6, orders.Count);
        Assert.Equal(
            new[]
            {
                OrderStatus.New,
                OrderStatus.InProgress,
                OrderStatus.Ready,
                OrderStatus.Delivered,
                OrderStatus.Cancelled,
            }.OrderBy(s => s),
            orders.Select(o => o.Status).Distinct().OrderBy(s => s));

        IReadOnlyList<Bouquet> bouquets = Bouquets.ListAll();
        Bouquet tenderness = bouquets.Single(b => b.Name == "Нежность");

        // Доставленный заказ: доставка в сумме, сумма зафиксирована (2 500 + 350).
        Order delivered = Assert.Single(orders, o => o.Status == OrderStatus.Delivered);
        Assert.True(delivered.DeliveryNeeded);
        Assert.Equal("ул. Ленина, 12, кв. 5", delivered.Address);
        Assert.Equal(Today.AddDays(-5), delivered.DeliveryDate);
        Assert.Equal(350_00, delivered.DeliveryCostKopecks);
        Assert.Equal(2_850_00, delivered.TotalKopecks);
        Assert.Equal(tenderness.Id, delivered.BouquetId);
        Assert.Equal(Today.AddDays(-6), delivered.CreatedOn);
        Assert.Equal("Иванова Анна", delivered.Client?.Name);

        // Готовый к выдаче — без доставки, 2 500,00.
        Order ready = Assert.Single(orders, o => o.Status == OrderStatus.Ready);
        Assert.False(ready.DeliveryNeeded);
        Assert.Equal(2_500_00, ready.TotalKopecks);

        // В сборке — букет «в сборке»: 3 розы (150,00) + 2 герберы (70,00)
        // + крафт 120,00 = 710,00, плюс доставка 400,00 = 1 110,00.
        Order inProgress = Assert.Single(orders, o => o.Status == OrderStatus.InProgress);
        Bouquet custom = bouquets.Single(b => b.Kind == BouquetKind.Custom);
        Assert.Equal(custom.Id, inProgress.BouquetId);
        Assert.True(inProgress.DeliveryNeeded);
        Assert.False(string.IsNullOrWhiteSpace(inProgress.Address));
        Assert.Equal(400_00, inProgress.DeliveryCostKopecks);
        Assert.Equal(1_110_00, inProgress.TotalKopecks);

        // Новые заказы: один просрочен (срок вчера), один в срок; отменённый.
        Order[] fresh = orders.Where(o => o.Status == OrderStatus.New).ToArray();
        Assert.Equal(2, fresh.Length);
        Order overdue = Assert.Single(
            fresh, o => OrderEngine.IsOverdue(o.Status, o.ReadyOn, Today));
        Assert.Equal(Today.AddDays(-1), overdue.ReadyOn);
        Assert.Equal(1_900_00, overdue.TotalKopecks);
        Bouquet spring = bouquets.Single(b => b.Name == "Весенний");
        Assert.Equal(spring.Id, overdue.BouquetId);
        Order onTime = fresh.Single(o => !OrderEngine.IsOverdue(o.Status, o.ReadyOn, Today));
        Assert.Equal(Today.AddDays(3), onTime.ReadyOn);
        Assert.Equal(1_350_00, onTime.TotalKopecks);

        Order cancelled = Assert.Single(orders, o => o.Status == OrderStatus.Cancelled);
        Assert.Equal(1_900_00, cancelled.TotalKopecks);
    }

    [Fact]
    public void SeedIfEmpty_ReadyAndDeliveredOrders_WriteOffStockThroughOrderStockUses()
    {
        Assert.True(Seed(Today));

        using FloraDbContext db = _fixture.Factory.CreateDbContext();
        Assert.NotEmpty(db.OrderStockUses.ToList());

        List<FlowerBatch> batches = Batches.ListAll().ToList();
        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);

        // Розы: 20 + 12 + 8 + 3 = 43; списано дважды по 5 → 33.
        long roseId = flowers.Values.Single(f => f.Name == "Роза").Id;
        Assert.Equal(33, batches.Where(b => b.FlowerId == roseId).Sum(b => b.Remaining));

        // Хризантемы: 24 + 5 = 29; списано дважды по 3 → 23.
        long chrysId = flowers.Values.Single(f => f.Name == "Хризантема").Id;
        Assert.Equal(23, batches.Where(b => b.FlowerId == chrysId).Sum(b => b.Remaining));

        // Завядшая партия не тронута.
        Assert.Equal(3, batches.Single(b => b.ExpiresOn < Today).Remaining);
    }

    [Fact]
    public void SeedIfEmpty_SecondCall_ReturnsFalse_AndDoesNotDuplicate()
    {
        Assert.True(Seed(Today));
        int flowers = Flowers.ListAll().Count;
        int batches = Batches.ListAll().Count;
        int orders = Orders.ListAll().Count;

        Assert.False(Seed(Today));
        Assert.False(DemoDataSeeder.SeedIfEmpty(
            Flowers, Suppliers, Packaging, Clients, Batches, Bouquets, Orders, Today));

        Assert.Equal(flowers, Flowers.ListAll().Count);
        Assert.Equal(batches, Batches.ListAll().Count);
        Assert.Equal(orders, Orders.ListAll().Count);
    }

    [Fact]
    public void SeedIfEmpty_WithExistingData_ReturnsFalse_AndAddsNothing()
    {
        Suppliers.Add(new Supplier { Name = "Свой поставщик" });

        Assert.False(Seed(Today));

        Assert.Single(Suppliers.ListAll());
        Assert.Empty(Flowers.ListAll());
        Assert.Empty(Batches.ListAll());
        Assert.Empty(Orders.ListAll());
    }

    [Fact]
    public void SeedIfEmpty_AfterFullDataReset_FillsDemoDatabaseAgain()
    {
        Assert.True(Seed(Today));
        new EfDataResetRepository(_fixture.Factory).ResetAll();
        Assert.Empty(Flowers.ListAll());

        Assert.True(Seed(Today));

        Assert.Equal(6, Flowers.ListAll().Count);
        Assert.Equal(6, Orders.ListAll().Count);
    }

    [Fact]
    public void SeedIfEmpty_NullArguments_ThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            DemoDataSeeder.SeedIfEmpty((IDbContextFactory<FloraDbContext>)null!, Today));
        Assert.Throws<ArgumentNullException>(() =>
            DemoDataSeeder.SeedIfEmpty(
                null!, Suppliers, Packaging, Clients, Batches, Bouquets, Orders, Today));
        Assert.Throws<ArgumentNullException>(() =>
            DemoDataSeeder.SeedIfEmpty(
                Flowers, Suppliers, Packaging, Clients, Batches, Bouquets, null!, Today));
    }

    [Fact]
    public void SeededData_FeedsReports_ShelfStockAndSales()
    {
        Assert.True(Seed(Today));

        Dictionary<long, Flower> flowers = Flowers.ListAll().ToDictionary(f => f.Id);
        List<FlowerBatch> batches = Batches.ListAll().ToList();

        IReadOnlyList<ShelfReportRow> shelf =
            ReportEngine.ShelfReport(batches, flowers, Today, ShelfPolicy.Default);
        // 9 партий с остатком (две уценённые — роза и хризантема — списаны
        // в готовые заказы целиком): 4 свежих, 2 «скоро завянет», 2 уценённых,
        // 1 завядшая; итог по цене со скидкой — 13 678,00.
        Assert.Equal(9, shelf.Count);
        Assert.Equal(4, shelf.Count(r => r.Status == ShelfStatus.Fresh));
        Assert.Equal(2, shelf.Count(r => r.Status == ShelfStatus.ExpiringSoon));
        Assert.Equal(2, shelf.Count(r => r.Status == ShelfStatus.Discounted));
        Assert.Equal(1, shelf.Count(r => r.Status == ShelfStatus.Expired));
        Assert.Equal(13_678_00, shelf.Sum(r => r.LineTotalKopecks));

        IReadOnlyList<StockReportRow> stock = ReportEngine.StockReport(batches, flowers);
        Assert.Equal(9, stock.Count);
        Assert.Equal(8_725_00, stock.Sum(r => r.PurchaseValueKopecks));
        Assert.Equal(14_560_00, stock.Sum(r => r.SellingValueKopecks));

        // Продажи за месяц: один доставленный заказ на 2 850,00.
        SalesReport sales = ReportEngine.SalesReport(
            Orders.ListAll(), Today.AddDays(-30), Today);
        Assert.Equal(1, sales.OrderCount);
        Assert.Equal(1, sales.BouquetCount);
        Assert.Equal(2_850_00, sales.TotalKopecks);
        Assert.Equal(2_850_00, sales.AverageCheckKopecks);
    }
}
