using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт ReportEngine шага 9: отчёт по срокам, по остаткам и продажи
/// за период — фильтры, сортировки, статусы/скидки, стоимости и отказы.
/// </summary>
public class ReportEngineContractTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    private static readonly Dictionary<long, Flower> Flowers = new()
    {
        [1] = new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 },
        [2] = new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5 },
    };

    private static FlowerBatch Batch(
        long id, long flowerId, int remaining, DateOnly expiresOn, long purchase = 90_00) =>
        new()
        {
            Id = id,
            FlowerId = flowerId,
            SupplierId = 1,
            Quantity = Math.Max(remaining, 1),
            Remaining = remaining,
            ArrivedOn = expiresOn.AddDays(-6),
            ExpiresOn = expiresOn,
            PurchasePriceKopecks = purchase,
        };

    private static Order Delivered(long id, DateOnly createdOn, long totalKopecks) => new()
    {
        Id = id,
        ClientId = 1,
        BouquetId = 1,
        CreatedOn = createdOn,
        ReadyOn = createdOn,
        Status = OrderStatus.Delivered,
        TotalKopecks = totalKopecks,
    };

    [Fact]
    public void ShelfReport_FiltersZeroRemainingAndUnknownFlower_AndSortsByExpiryThenId()
    {
        var batches = new[]
        {
            Batch(5, 1, 10, new DateOnly(2026, 12, 25)),
            Batch(1, 1, 5, new DateOnly(2026, 12, 19)),
            Batch(2, 1, 3, new DateOnly(2026, 12, 17)),
            Batch(7, 2, 1, new DateOnly(2026, 12, 20)),
            Batch(3, 2, 4, new DateOnly(2026, 12, 20)),
            Batch(4, 2, 0, new DateOnly(2026, 12, 25)),
            Batch(6, 99, 2, new DateOnly(2026, 12, 25)),
        };

        IReadOnlyList<ShelfReportRow> rows =
            ReportEngine.ShelfReport(batches, Flowers, Today, ShelfPolicy.Default);

        Assert.Equal(
            new long[] { 2, 1, 3, 7, 5 },
            rows.Select(r => r.BatchId).ToArray());
    }

    [Fact]
    public void ShelfReport_ComputesStatusesDiscountsPricesAndLineTotals()
    {
        var batches = new[]
        {
            Batch(1, 1, 10, new DateOnly(2026, 12, 25)), // свежий, 8 дней
            Batch(2, 2, 4, new DateOnly(2026, 12, 20)),  // скоро завянет, 3 дня
            Batch(3, 1, 5, new DateOnly(2026, 12, 19)),  // уценка 20 %, 2 дня
            Batch(4, 1, 3, new DateOnly(2026, 12, 17)),  // завял, 0 дней
        };

        IReadOnlyList<ShelfReportRow> rows =
            ReportEngine.ShelfReport(batches, Flowers, Today, ShelfPolicy.Default);

        ShelfReportRow fresh = rows.Single(r => r.BatchId == 1);
        Assert.Equal(1, fresh.FlowerId);
        Assert.Equal("Роза", fresh.FlowerName);
        Assert.Equal(new DateOnly(2026, 12, 19), fresh.ArrivedOn);
        Assert.Equal(new DateOnly(2026, 12, 25), fresh.ExpiresOn);
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal(ShelfStatus.Fresh, fresh.Status);
        Assert.Equal(0, fresh.DiscountPercent);
        Assert.Equal(10, fresh.Remaining);
        Assert.Equal(150_00, fresh.PriceKopecks);
        Assert.Equal(150_00, fresh.FinalPriceKopecks);
        Assert.Equal(1_500_00, fresh.LineTotalKopecks);

        ShelfReportRow soon = rows.Single(r => r.BatchId == 2);
        Assert.Equal("Хризантема", soon.FlowerName);
        Assert.Equal(3, soon.DaysLeft);
        Assert.Equal(ShelfStatus.ExpiringSoon, soon.Status);
        Assert.Equal(0, soon.DiscountPercent);
        Assert.Equal(80_00, soon.PriceKopecks);
        Assert.Equal(80_00, soon.FinalPriceKopecks);
        Assert.Equal(320_00, soon.LineTotalKopecks);

        ShelfReportRow discounted = rows.Single(r => r.BatchId == 3);
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, discounted.Status);
        Assert.Equal(20, discounted.DiscountPercent);
        Assert.Equal(150_00, discounted.PriceKopecks);
        Assert.Equal(120_00, discounted.FinalPriceKopecks);
        Assert.Equal(600_00, discounted.LineTotalKopecks);

        ShelfReportRow expired = rows.Single(r => r.BatchId == 4);
        Assert.Equal(0, expired.DaysLeft);
        Assert.Equal(ShelfStatus.Expired, expired.Status);
        Assert.Equal(0, expired.DiscountPercent);
        Assert.Equal(150_00, expired.PriceKopecks);
        Assert.Equal(0, expired.FinalPriceKopecks);
        Assert.Equal(0, expired.LineTotalKopecks);
    }

    [Fact]
    public void ShelfReport_ZeroDiscountPolicy_ReturnsExpiringSoonWithOriginalPrice()
    {
        var policy = new ShelfPolicy(3, 2, 0);
        var batches = new[] { Batch(1, 1, 5, new DateOnly(2026, 12, 19)) };

        ShelfReportRow row = Assert.Single(
            ReportEngine.ShelfReport(batches, Flowers, Today, policy));

        Assert.Equal(ShelfStatus.ExpiringSoon, row.Status);
        Assert.Equal(0, row.DiscountPercent);
        Assert.Equal(150_00, row.FinalPriceKopecks);
        Assert.Equal(750_00, row.LineTotalKopecks);
    }

    [Fact]
    public void ShelfReport_EmptyBatches_ReturnsEmptyList()
    {
        Assert.Empty(ReportEngine.ShelfReport(
            Array.Empty<FlowerBatch>(), Flowers, Today, ShelfPolicy.Default));
    }

    [Fact]
    public void ShelfReport_NullBatches_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ReportEngine.ShelfReport(null!, Flowers, Today, ShelfPolicy.Default));
    }

    [Fact]
    public void ShelfReport_NullFlowers_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ReportEngine.ShelfReport(
                Array.Empty<FlowerBatch>(), null!, Today, ShelfPolicy.Default));
    }

    [Fact]
    public void ShelfReport_NullPolicy_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ReportEngine.ShelfReport(
                Array.Empty<FlowerBatch>(), Flowers, Today, null!));
    }

    [Fact]
    public void StockReport_FiltersZeroRemainingAndUnknown_IncludesExpired()
    {
        var batches = new[]
        {
            Batch(1, 1, 5, new DateOnly(2026, 12, 19)),
            Batch(2, 1, 0, new DateOnly(2026, 12, 25)),
            Batch(3, 99, 2, new DateOnly(2026, 12, 25)),
            Batch(4, 1, 3, new DateOnly(2026, 12, 17)),
            Batch(5, 2, 4, new DateOnly(2026, 12, 20)),
        };

        IReadOnlyList<StockReportRow> rows =
            ReportEngine.StockReport(batches, Flowers);

        Assert.Equal(new long[] { 4, 1, 5 }, rows.Select(r => r.BatchId).ToArray());
        Assert.Contains(rows, r => r.BatchId == 4);
    }

    [Fact]
    public void StockReport_SortsByFlowerNameOrdinalThenExpiresOnThenBatchId()
    {
        var flowers = new Dictionary<long, Flower>
        {
            [1] = new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 },
            [2] = new Flower { Id = 2, Name = "Астра", PriceKopecks = 80_00, ShelfLifeDays = 5 },
        };
        var batches = new[]
        {
            Batch(1, 1, 5, new DateOnly(2026, 12, 25)),
            Batch(2, 2, 4, new DateOnly(2026, 12, 25)),
            Batch(4, 2, 4, new DateOnly(2026, 12, 19)),
            Batch(3, 2, 4, new DateOnly(2026, 12, 19)),
        };

        IReadOnlyList<StockReportRow> rows = ReportEngine.StockReport(batches, flowers);

        Assert.Equal(new long[] { 3, 4, 2, 1 }, rows.Select(r => r.BatchId).ToArray());
        Assert.Equal(
            new[] { "Астра", "Астра", "Астра", "Роза" },
            rows.Select(r => r.FlowerName).ToArray());
    }

    [Fact]
    public void StockReport_ComputesPurchaseAndSellingPricesAndValues()
    {
        var batches = new[] { Batch(1, 1, 4, new DateOnly(2026, 12, 17), 90_00) };

        StockReportRow row = Assert.Single(ReportEngine.StockReport(batches, Flowers));

        Assert.Equal(4, row.Remaining);
        Assert.Equal(90_00, row.PurchasePriceKopecks);
        Assert.Equal(150_00, row.SellingPriceKopecks);
        Assert.Equal(360_00, row.PurchaseValueKopecks);
        Assert.Equal(600_00, row.SellingValueKopecks);
    }

    [Fact]
    public void StockReport_EmptyBatches_ReturnsEmptyList()
    {
        Assert.Empty(ReportEngine.StockReport(Array.Empty<FlowerBatch>(), Flowers));
    }

    [Fact]
    public void StockReport_NullBatches_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ReportEngine.StockReport(null!, Flowers));
    }

    [Fact]
    public void StockReport_NullFlowers_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ReportEngine.StockReport(Array.Empty<FlowerBatch>(), null!));
    }

    [Fact]
    public void SalesReport_FromGreaterThanTo_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            ReportEngine.SalesReport(
                Array.Empty<Order>(),
                new DateOnly(2026, 12, 19),
                new DateOnly(2026, 12, 18)));
    }

    [Fact]
    public void SalesReport_NullOrders_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ReportEngine.SalesReport(
                null!,
                new DateOnly(2026, 12, 1),
                new DateOnly(2026, 12, 18)));
    }

    [Fact]
    public void SalesReport_FiltersDeliveredInclusivePeriod_AndSortsByCreatedOnThenId()
    {
        var orders = new[]
        {
            Delivered(1, new DateOnly(2026, 12, 2), 100_00),
            new Order
            {
                Id = 2, CreatedOn = new DateOnly(2026, 12, 5), Status = OrderStatus.New,
                TotalKopecks = 999_00,
            },
            new Order
            {
                Id = 3, CreatedOn = new DateOnly(2026, 12, 5), Status = OrderStatus.InProgress,
                TotalKopecks = 999_00,
            },
            new Order
            {
                Id = 4, CreatedOn = new DateOnly(2026, 12, 5), Status = OrderStatus.Ready,
                TotalKopecks = 999_00,
            },
            Delivered(5, new DateOnly(2026, 12, 5), 200_00),
            new Order
            {
                Id = 6, CreatedOn = new DateOnly(2026, 12, 5), Status = OrderStatus.Cancelled,
                TotalKopecks = 999_00,
            },
            Delivered(7, new DateOnly(2026, 12, 1), 50_00),
            Delivered(8, new DateOnly(2026, 12, 19), 50_00),
            Delivered(9, new DateOnly(2026, 12, 2), 300_00),
            Delivered(10, new DateOnly(2026, 12, 18), 50_00),
        };

        SalesReport report = ReportEngine.SalesReport(
            orders, new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 18));

        Assert.Equal(4, report.OrderCount);
        Assert.Equal(4, report.BouquetCount);
        Assert.Equal(650_00, report.TotalKopecks);
        Assert.Equal(162_50, report.AverageCheckKopecks);
        Assert.Equal(
            new long[] { 1, 9, 5, 10 },
            report.Orders.Select(o => o.Id).ToArray());
    }

    [Fact]
    public void SalesReport_NoDeliveredOrdersInPeriod_ReturnsZeroesAndEmptyOrders()
    {
        var orders = new[]
        {
            new Order
            {
                Id = 1, CreatedOn = new DateOnly(2026, 12, 5), Status = OrderStatus.Ready,
                TotalKopecks = 100_00,
            },
            Delivered(2, new DateOnly(2026, 11, 30), 200_00),
            Delivered(3, new DateOnly(2026, 12, 19), 300_00),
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
    public void SalesReport_AverageCheck_RoundsHalfAwayFromZero()
    {
        var orders = new[]
        {
            Delivered(1, new DateOnly(2026, 12, 5), 100_00),
            Delivered(2, new DateOnly(2026, 12, 6), 100_01),
        };

        SalesReport report = ReportEngine.SalesReport(
            orders, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 18));

        Assert.Equal(2, report.OrderCount);
        Assert.Equal(200_01, report.TotalKopecks);
        Assert.Equal(10_001, report.AverageCheckKopecks);
    }
}
