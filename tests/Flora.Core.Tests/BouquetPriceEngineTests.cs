using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Цены букетов: готовый по составу (справочные цены + упаковка),
/// «в сборке» по текущим остаткам с уценкой (сначала истекающие партии,
/// не хватает — null), предложения склада на дату.
/// </summary>
public class BouquetPriceEngineTests
{
    private static readonly Dictionary<long, long> Prices = new()
    {
        [1] = 150_00, // Роза
        [2] = 80_00,  // Хризантема
    };

    // --- CompositionPriceKopecks ---

    [Fact]
    public void CompositionPrice_SumsFlowerPricesAndPackaging()
    {
        var lines = new[] { new BouquetLine(1, 5), new BouquetLine(2, 3) };

        long price = BouquetPriceEngine.CompositionPriceKopecks(lines, Prices, 120_00);

        // 5 × 150,00 + 3 × 80,00 + 120,00 = 1 110,00
        Assert.Equal(1_110_00, price);
    }

    [Fact]
    public void CompositionPrice_WithoutPackaging_IsFlowersOnly()
    {
        var lines = new[] { new BouquetLine(1, 5), new BouquetLine(2, 3) };

        Assert.Equal(990_00, BouquetPriceEngine.CompositionPriceKopecks(lines, Prices, 0));
    }

    [Fact]
    public void CompositionPrice_EmptyComposition_IsPackagingOnly()
    {
        Assert.Equal(120_00, BouquetPriceEngine.CompositionPriceKopecks(
            Array.Empty<BouquetLine>(), Prices, 120_00));
        Assert.Equal(0, BouquetPriceEngine.CompositionPriceKopecks(
            Array.Empty<BouquetLine>(), Prices, 0));
    }

    [Fact]
    public void CompositionPrice_DuplicateFlowerLines_AreSummed()
    {
        var lines = new[] { new BouquetLine(1, 2), new BouquetLine(1, 3) };

        Assert.Equal(750_00, BouquetPriceEngine.CompositionPriceKopecks(lines, Prices, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CompositionPrice_NonPositiveQuantity_Throws(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                new[] { new BouquetLine(1, quantity) }, Prices, 0));
    }

    [Fact]
    public void CompositionPrice_UnknownFlower_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                new[] { new BouquetLine(99, 1) }, Prices, 0));
    }

    [Fact]
    public void CompositionPrice_NegativePackaging_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                new[] { new BouquetLine(1, 1) }, Prices, -1));
    }

    [Fact]
    public void CompositionPrice_NegativeFlowerPrice_Throws()
    {
        var prices = new Dictionary<long, long> { [1] = -1 };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                new[] { new BouquetLine(1, 1) }, prices, 0));
    }

    [Fact]
    public void CompositionPrice_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(null!, Prices, 0));
        Assert.Throws<ArgumentNullException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                Array.Empty<BouquetLine>(), null!, 0));
    }

    // --- CustomPriceKopecks ---

    private static StockOffer Offer(
        long batchId, long flowerId, int remaining, DateOnly expiresOn, long unitPrice) =>
        new(batchId, flowerId, remaining, expiresOn, unitPrice);

    [Fact]
    public void CustomPrice_TakesExpiringBatchesFirst_AndAddsPackaging()
    {
        // Роза: партия A — 5 шт по 120,00 (уценена, истекает 19.12),
        // партия B — 10 шт по 150,00 (свежая, 25.12).
        var offers = new[]
        {
            Offer(2, 1, 10, new DateOnly(2026, 12, 25), 150_00),
            Offer(1, 1, 5, new DateOnly(2026, 12, 19), 120_00),
        };
        var lines = new[] { new BouquetLine(1, 7) };

        long? price = BouquetPriceEngine.CustomPriceKopecks(lines, offers, 120_00);

        // 5 × 120,00 + 2 × 150,00 + 120,00 = 1 020,00
        Assert.Equal(1_020_00, price);
    }

    [Fact]
    public void CustomPrice_ExactStock_NoPackaging()
    {
        var offers = new[]
        {
            Offer(1, 1, 5, new DateOnly(2026, 12, 19), 120_00),
            Offer(2, 1, 10, new DateOnly(2026, 12, 25), 150_00),
        };

        long? price = BouquetPriceEngine.CustomPriceKopecks(
            new[] { new BouquetLine(1, 15) }, offers, 0);

        Assert.Equal(5 * 120_00 + 10 * 150_00, price);
    }

    [Fact]
    public void CustomPrice_NotEnoughStock_ReturnsNull()
    {
        var offers = new[]
        {
            Offer(1, 1, 5, new DateOnly(2026, 12, 19), 120_00),
            Offer(2, 1, 10, new DateOnly(2026, 12, 25), 150_00),
        };

        Assert.Null(BouquetPriceEngine.CustomPriceKopecks(
            new[] { new BouquetLine(1, 16) }, offers, 0));
    }

    [Fact]
    public void CustomPrice_SeveralFlowers_SumsLinesAndPackaging()
    {
        var offers = new[]
        {
            Offer(1, 1, 5, new DateOnly(2026, 12, 19), 120_00),
            Offer(2, 2, 10, new DateOnly(2026, 12, 25), 80_00),
        };
        var lines = new[] { new BouquetLine(1, 2), new BouquetLine(2, 3) };

        long? price = BouquetPriceEngine.CustomPriceKopecks(lines, offers, 120_00);

        // 2 × 120,00 + 3 × 80,00 + 120,00 = 600,00
        Assert.Equal(600_00, price);
    }

    [Fact]
    public void CustomPrice_MissingSecondFlower_ReturnsNull()
    {
        var offers = new[] { Offer(1, 1, 5, new DateOnly(2026, 12, 19), 120_00) };
        var lines = new[] { new BouquetLine(1, 2), new BouquetLine(2, 1) };

        Assert.Null(BouquetPriceEngine.CustomPriceKopecks(lines, offers, 0));
    }

    [Fact]
    public void CustomPrice_ZeroRemainingOffersAreIgnored()
    {
        var offers = new[]
        {
            Offer(1, 1, 0, new DateOnly(2026, 12, 19), 120_00),
            Offer(2, 1, 3, new DateOnly(2026, 12, 25), 150_00),
        };

        long? price = BouquetPriceEngine.CustomPriceKopecks(
            new[] { new BouquetLine(1, 2) }, offers, 0);

        Assert.Equal(300_00, price);
    }

    [Fact]
    public void CustomPrice_SameExpiry_TakesLowerBatchIdFirst()
    {
        DateOnly expires = new(2026, 12, 25);
        var offers = new[]
        {
            Offer(2, 1, 1, expires, 150_00),
            Offer(1, 1, 1, expires, 120_00),
        };

        long? price = BouquetPriceEngine.CustomPriceKopecks(
            new[] { new BouquetLine(1, 1) }, offers, 0);

        Assert.Equal(120_00, price);
    }

    [Fact]
    public void CustomPrice_EmptyComposition_IsPackagingOnly()
    {
        Assert.Equal(120_00, BouquetPriceEngine.CustomPriceKopecks(
            Array.Empty<BouquetLine>(), Array.Empty<StockOffer>(), 120_00));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CustomPrice_NonPositiveQuantity_Throws(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CustomPriceKopecks(
                new[] { new BouquetLine(1, quantity) }, Array.Empty<StockOffer>(), 0));
    }

    [Fact]
    public void CustomPrice_NegativePackagingOrUnitPrice_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CustomPriceKopecks(
                Array.Empty<BouquetLine>(), Array.Empty<StockOffer>(), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CustomPriceKopecks(
                new[] { new BouquetLine(1, 1) },
                new[] { Offer(1, 1, 5, new DateOnly(2026, 12, 25), -1) },
                0));
    }

    // --- BuildOffers ---

    [Fact]
    public void AvailableByFlower_SumsRemainingPerFlower_AndSkipsZero()
    {
        var offers = new[]
        {
            Offer(1, 1, 5, new DateOnly(2026, 12, 19), 120_00),
            Offer(2, 1, 10, new DateOnly(2026, 12, 25), 150_00),
            Offer(3, 2, 7, new DateOnly(2026, 12, 25), 80_00),
            Offer(4, 2, 0, new DateOnly(2026, 12, 19), 60_00),
        };

        IReadOnlyDictionary<long, int> available = BouquetPriceEngine.AvailableByFlower(offers);

        Assert.Equal(15, available[1]);
        Assert.Equal(7, available[2]);
        Assert.Empty(BouquetPriceEngine.AvailableByFlower(Array.Empty<StockOffer>()));
    }

    [Fact]
    public void AvailableByFlower_NullOffers_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => BouquetPriceEngine.AvailableByFlower(null!));
    }

    [Fact]
    public void BuildOffers_KeepsOnlyPositiveNotExpiredBatchesOfKnownFlowers()
    {
        // Сегодня 18.12.2026: партия 19.12 — дней 2 (уценка 20 % → 120,00),
        // 25.12 — свежая (150,00), 17.12 — завяла, нулевой остаток — не предлагается.
        var flowers = new Dictionary<long, Flower>
        {
            [1] = new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 },
        };
        var today = new DateOnly(2026, 12, 18);
        var batches = new[]
        {
            new FlowerBatch { Id = 1, FlowerId = 1, Remaining = 5, ExpiresOn = new DateOnly(2026, 12, 19) },
            new FlowerBatch { Id = 2, FlowerId = 1, Remaining = 10, ExpiresOn = new DateOnly(2026, 12, 25) },
            new FlowerBatch { Id = 3, FlowerId = 1, Remaining = 0, ExpiresOn = new DateOnly(2026, 12, 19) },
            new FlowerBatch { Id = 4, FlowerId = 1, Remaining = 3, ExpiresOn = new DateOnly(2026, 12, 17) },
            new FlowerBatch { Id = 5, FlowerId = 99, Remaining = 4, ExpiresOn = new DateOnly(2026, 12, 25) },
        };

        IReadOnlyList<StockOffer> offers = BouquetPriceEngine.BuildOffers(
            batches, flowers, today, ShelfPolicy.Default);

        Assert.Equal(2, offers.Count);
        StockOffer discounted = offers.Single(o => o.BatchId == 1);
        Assert.Equal(1, discounted.FlowerId);
        Assert.Equal(5, discounted.Remaining);
        Assert.Equal(new DateOnly(2026, 12, 19), discounted.ExpiresOn);
        Assert.Equal(120_00, discounted.UnitPriceKopecks);

        StockOffer fresh = offers.Single(o => o.BatchId == 2);
        Assert.Equal(150_00, fresh.UnitPriceKopecks);
    }

    [Fact]
    public void BuildOffers_WithCustomPolicy_AppliesItsThresholdsAndPercent()
    {
        var flowers = new Dictionary<long, Flower>
        {
            [1] = new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 },
        };
        var today = new DateOnly(2026, 12, 18);
        var batches = new[]
        {
            new FlowerBatch { Id = 1, FlowerId = 1, Remaining = 5, ExpiresOn = new DateOnly(2026, 12, 21) },
        };
        var policy = new ShelfPolicy(5, 4, 10); // дней 4 → уценка 10 % → 135,00

        IReadOnlyList<StockOffer> offers = BouquetPriceEngine.BuildOffers(
            batches, flowers, today, policy);

        Assert.Equal(135_00, Assert.Single(offers).UnitPriceKopecks);
    }

    [Fact]
    public void BuildOffers_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => BouquetPriceEngine.BuildOffers(
            null!, new Dictionary<long, Flower>(), new DateOnly(2026, 12, 18), ShelfPolicy.Default));
        Assert.Throws<ArgumentNullException>(() => BouquetPriceEngine.BuildOffers(
            Array.Empty<FlowerBatch>(), null!, new DateOnly(2026, 12, 18), ShelfPolicy.Default));
        Assert.Throws<ArgumentNullException>(() => BouquetPriceEngine.BuildOffers(
            Array.Empty<FlowerBatch>(), new Dictionary<long, Flower>(), new DateOnly(2026, 12, 18), null!));
    }
}
