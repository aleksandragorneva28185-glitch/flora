using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Отчёты (ФТ-7, finance-rules.md раздел 8): по срокам — партии с остатком,
/// статус, уценка, стоимость по цене со скидкой (завядшие — 0); по остаткам —
/// закупочная и продажная цена справочника без уценки; продажи за период —
/// доставленные заказы по дате создания, суммы заказов, средний чек.
/// </summary>
public class ReportEngineTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    private static readonly Dictionary<long, Flower> Flowers = new()
    {
        [1] = new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 },
        [2] = new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5 },
    };

    private static FlowerBatch Batch(
        long id,
        long flowerId,
        int remaining,
        DateOnly expiresOn,
        long purchase = 90_00) =>
        new()
        {
            Id = id,
            FlowerId = flowerId,
            SupplierId = 1,
            Quantity = Math.Max(remaining, 1),
            Remaining = remaining,
            ArrivedOn = expiresOn.AddDays(-4),
            ExpiresOn = expiresOn,
            PurchasePriceKopecks = purchase,
        };

    // ---------- Отчёт по срокам ----------

    [Fact]
    public void ShelfReport_OrdersByExpiry_SkipsEmptyAndUnknown_ComputesStatusesDiscountsAndTotals()
    {
        // 18.12.2026, пороги по умолчанию: предупреждение 3, уценка 2, скидка 20 %.
        var batches = new[]
        {
            Batch(5, 1, 10, new DateOnly(2026, 12, 25)), // роза: 8 дней → свежий, 150,00 × 10 = 1 500,00
            Batch(1, 1, 5, new DateOnly(2026, 12, 19)),  // роза: 2 дня → уценка 20 % → 120,00 × 5 = 600,00
            Batch(2, 1, 3, new DateOnly(2026, 12, 17)),  // роза: завяла → цена 0, итог 0
            Batch(3, 2, 4, new DateOnly(2026, 12, 20)),  // хризантема: 3 дня → скоро завянет, 80,00 × 4 = 320,00
            Batch(4, 2, 0, new DateOnly(2026, 12, 25)),  // остаток 0 → пропускается
            Batch(6, 99, 2, new DateOnly(2026, 12, 25)), // цветка нет в справочнике → пропускается
            Batch(7, 2, 1, new DateOnly(2026, 12, 18)),  // хризантема: 1 день → уценка 20 % → 64,00 × 1 = 64,00
        };

        IReadOnlyList<ShelfReportRow> rows = ReportEngine.ShelfReport(batches, Flowers, Today, ShelfPolicy.Default);

        Assert.Equal(new long[] { 2, 7, 1, 3, 5 }, rows.Select(r => r.BatchId).ToArray());

        ShelfReportRow expired = rows[0];
        Assert.Equal("Роза", expired.FlowerName);
        Assert.Equal(new DateOnly(2026, 12, 17), expired.ExpiresOn);
        Assert.Equal(0, expired.DaysLeft);
        Assert.Equal(ShelfStatus.Expired, expired.Status);
        Assert.Equal(0, expired.DiscountPercent);
        Assert.Equal(3, expired.Remaining);
        Assert.Equal(150_00, expired.PriceKopecks);
        Assert.Equal(0, expired.FinalPriceKopecks);
        Assert.Equal(0, expired.LineTotalKopecks);

        ShelfReportRow discountedChrys = rows[1];
        Assert.Equal(2, discountedChrys.FlowerId);
        Assert.Equal(1, discountedChrys.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, discountedChrys.Status);
        Assert.Equal(20, discountedChrys.DiscountPercent);
        Assert.Equal(64_00, discountedChrys.FinalPriceKopecks);
        Assert.Equal(64_00, discountedChrys.LineTotalKopecks);

        ShelfReportRow discountedRose = rows[2];
        Assert.Equal(2, discountedRose.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, discountedRose.Status);
        Assert.Equal(20, discountedRose.DiscountPercent);
        Assert.Equal(150_00, discountedRose.PriceKopecks);
        Assert.Equal(120_00, discountedRose.FinalPriceKopecks);
        Assert.Equal(600_00, discountedRose.LineTotalKopecks);

        ShelfReportRow soon = rows[3];
        Assert.Equal(3, soon.DaysLeft);
        Assert.Equal(ShelfStatus.ExpiringSoon, soon.Status);
        Assert.Equal(0, soon.DiscountPercent);
        Assert.Equal(80_00, soon.FinalPriceKopecks);
        Assert.Equal(320_00, soon.LineTotalKopecks);

        ShelfReportRow fresh = rows[4];
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal(ShelfStatus.Fresh, fresh.Status);
        Assert.Equal(0, fresh.DiscountPercent);
        Assert.Equal(150_00, fresh.FinalPriceKopecks);
        Assert.Equal(1_500_00, fresh.LineTotalKopecks);
        Assert.Equal(new DateOnly(2026, 12, 21), fresh.ArrivedOn);
    }

    [Fact]
    public void ShelfReport_UsesGivenPolicy_ZeroDiscountMeansNoMarkdown()
    {
        var batches = new[] { Batch(1, 1, 2, new DateOnly(2026, 12, 19)) };
        var policy = new ShelfPolicy(WarningDays: 3, DiscountDays: 2, DiscountPercent: 0);

        ShelfReportRow row = Assert.Single(ReportEngine.ShelfReport(batches, Flowers, Today, policy));

        // Скидка 0 — уценка не применяется, статус «скоро завянет».
        Assert.Equal(ShelfStatus.ExpiringSoon, row.Status);
        Assert.Equal(0, row.DiscountPercent);
        Assert.Equal(150_00, row.FinalPriceKopecks);
        Assert.Equal(300_00, row.LineTotalKopecks);
    }

    [Fact]
    public void ShelfReport_EmptyBatches_ReturnsEmpty()
    {
        Assert.Empty(ReportEngine.ShelfReport(Array.Empty<FlowerBatch>(), Flowers, Today, ShelfPolicy.Default));
    }

    // ---------- Отчёт по остаткам ----------

    [Fact]
    public void StockReport_SkipsEmptyAndUnknown_SortsByNameExpiryId_ValuesWithoutDiscount()
    {
        // Партии: роза 25.12 (id 5, 10 шт, закупка 90,00), роза 19.12 (id 1, 5 шт, закупка 90,00),
        // хризантема 25.12 (id 3, 4 шт, закупка 40,00), хризантема 25.12 (id 2, 1 шт, закупка 45,00),
        // хризантема завядшая 17.12 (id 4, 2 шт, закупка 40,00) — в отчёте по остаткам не исключается,
        // остаток 0 (id 6) и неизвестный цветок (id 7) — пропускаются.
        var batches = new[]
        {
            Batch(5, 1, 10, new DateOnly(2026, 12, 25), 90_00),
            Batch(1, 1, 5, new DateOnly(2026, 12, 19), 90_00),
            Batch(3, 2, 4, new DateOnly(2026, 12, 25), 40_00),
            Batch(2, 2, 1, new DateOnly(2026, 12, 25), 45_00),
            Batch(4, 2, 2, new DateOnly(2026, 12, 17), 40_00),
            Batch(6, 1, 0, new DateOnly(2026, 12, 25), 90_00),
            Batch(7, 99, 3, new DateOnly(2026, 12, 25), 90_00),
        };

        IReadOnlyList<StockReportRow> rows = ReportEngine.StockReport(batches, Flowers);

        // Сортировка: имя (Ordinal: «Роза» < «Хризантема»), затем срок, затем id.
        Assert.Equal(new long[] { 1, 5, 4, 2, 3 }, rows.Select(r => r.BatchId).ToArray());

        StockReportRow roseEarly = rows[0];
        Assert.Equal("Роза", roseEarly.FlowerName);
        Assert.Equal(new DateOnly(2026, 12, 19), roseEarly.ExpiresOn);
        Assert.Equal(5, roseEarly.Remaining);
        Assert.Equal(90_00, roseEarly.PurchasePriceKopecks);
        Assert.Equal(150_00, roseEarly.SellingPriceKopecks);
        Assert.Equal(450_00, roseEarly.PurchaseValueKopecks);
        Assert.Equal(750_00, roseEarly.SellingValueKopecks);

        StockReportRow expiredChrys = rows[2];
        Assert.Equal(new DateOnly(2026, 12, 17), expiredChrys.ExpiresOn);
        Assert.Equal(80_00, expiredChrys.SellingPriceKopecks);
        Assert.Equal(80_00, expiredChrys.PurchaseValueKopecks);
        Assert.Equal(160_00, expiredChrys.SellingValueKopecks);

        StockReportRow chrysCheap = rows[3];
        Assert.Equal(2, chrysCheap.BatchId);
        Assert.Equal(45_00, chrysCheap.PurchasePriceKopecks);
        Assert.Equal(45_00, chrysCheap.PurchaseValueKopecks);
        Assert.Equal(80_00, chrysCheap.SellingValueKopecks);
    }

    [Fact]
    public void StockReport_EmptyBatches_ReturnsEmpty()
    {
        Assert.Empty(ReportEngine.StockReport(Array.Empty<FlowerBatch>(), Flowers));
    }

    // ---------- Продажи за период ----------

    private static Order Order(
        long id,
        DateOnly createdOn,
        long totalKopecks,
        OrderStatus status = OrderStatus.Delivered) =>
        new()
        {
            Id = id,
            ClientId = 1,
            BouquetId = 1,
            CreatedOn = createdOn,
            ReadyOn = createdOn,
            Status = status,
            TotalKopecks = totalKopecks,
        };

    [Fact]
    public void SalesReport_FiltersDeliveredByCreatedOnRange_SumsFixedTotals_OrdersByCreatedOnThenId()
    {
        var orders = new[]
        {
            Order(1, new DateOnly(2026, 12, 1), 1_000_00),
            Order(6, new DateOnly(2026, 12, 1), 700_00),
            Order(2, new DateOnly(2026, 12, 18), 500_00),
            Order(3, new DateOnly(2026, 12, 19), 999_00), // вне периода
            Order(4, new DateOnly(2026, 12, 10), 300_00, OrderStatus.New),
            Order(5, new DateOnly(2026, 12, 10), 400_00, OrderStatus.Cancelled),
            Order(7, new DateOnly(2026, 11, 30), 100_00), // вне периода
        };

        SalesReport report = ReportEngine.SalesReport(
            orders, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 18));

        Assert.Equal(3, report.OrderCount);
        Assert.Equal(3, report.BouquetCount);
        Assert.Equal(2_200_00, report.TotalKopecks);
        // 220 000 / 3 = 73 333,33 коп. → 73 333 коп.
        Assert.Equal(73_333, report.AverageCheckKopecks);
        Assert.Equal(new long[] { 1, 6, 2 }, report.Orders.Select(o => o.Id).ToArray());
    }

    [Fact]
    public void SalesReport_PeriodBoundsAreInclusive()
    {
        var orders = new[]
        {
            Order(1, new DateOnly(2026, 12, 1), 100_00),
            Order(2, new DateOnly(2026, 12, 18), 200_00),
        };

        SalesReport report = ReportEngine.SalesReport(
            orders, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1));

        Assert.Single(report.Orders);
        Assert.Equal(1, report.OrderCount);
        Assert.Equal(100_00, report.TotalKopecks);
        Assert.Equal(100_00, report.AverageCheckKopecks);
    }

    [Fact]
    public void SalesReport_AverageRoundsHalfKopeckAwayFromZero()
    {
        var orders = new[]
        {
            Order(1, new DateOnly(2026, 12, 10), 100_01),
            Order(2, new DateOnly(2026, 12, 11), 100_00),
        };

        SalesReport report = ReportEngine.SalesReport(
            orders, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 18));

        // 20 001 / 2 = 10 000,5 коп. → 10 001 коп.
        Assert.Equal(2, report.OrderCount);
        Assert.Equal(200_01, report.TotalKopecks);
        Assert.Equal(10_001, report.AverageCheckKopecks);
    }

    [Fact]
    public void SalesReport_NoDeliveredInRange_ZeroesAndEmptyList()
    {
        var orders = new[]
        {
            Order(1, new DateOnly(2026, 12, 10), 100_00, OrderStatus.New),
            Order(2, new DateOnly(2026, 11, 10), 200_00),
        };

        SalesReport report = ReportEngine.SalesReport(
            orders, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 18));

        Assert.Equal(0, report.OrderCount);
        Assert.Equal(0, report.BouquetCount);
        Assert.Equal(0, report.TotalKopecks);
        Assert.Equal(0, report.AverageCheckKopecks);
        Assert.Empty(report.Orders);
    }

    [Fact]
    public void SalesReport_FromAfterTo_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ReportEngine.SalesReport(
            Array.Empty<Order>(), new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 1)));
    }
}
