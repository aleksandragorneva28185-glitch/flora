using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт BouquetPriceEngine шага 6: цена готового по составу,
/// цена сборки по остаткам с уценкой и порядком партий, предложения
/// склада, упаковка, пустой состав, нехватка и отказы на аргументах.
/// </summary>
public class BouquetPriceEngineContractTests
{
    private static readonly Dictionary<long, long> Prices = new()
    {
        [1] = 150_00, // Роза
        [2] = 80_00,  // Хризантема
    };

    private static StockOffer Offer(
        long batchId, long flowerId, int remaining, DateOnly expiresOn, long unitPrice) =>
        new(batchId, flowerId, remaining, expiresOn, unitPrice);

    [Fact]
    public void CompositionPrice_WithPackaging_SumsLinesAndPackaging()
    {
        var lines = new[] { new BouquetLine(1, 5), new BouquetLine(2, 3) };

        long price = BouquetPriceEngine.CompositionPriceKopecks(lines, Prices, 120_00);

        Assert.Equal(1_110_00, price);
    }

    [Fact]
    public void CompositionPrice_WithoutPackaging_IsFlowersOnly()
    {
        var lines = new[] { new BouquetLine(1, 5), new BouquetLine(2, 3) };

        Assert.Equal(990_00, BouquetPriceEngine.CompositionPriceKopecks(lines, Prices, 0));
    }

    [Fact]
    public void CompositionPrice_EmptyComposition_ReturnsPackagingOnly()
    {
        Assert.Equal(
            120_00,
            BouquetPriceEngine.CompositionPriceKopecks(
                Array.Empty<BouquetLine>(), Prices, 120_00));
        Assert.Equal(
            0,
            BouquetPriceEngine.CompositionPriceKopecks(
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
    public void CompositionPrice_NonPositiveQuantity_ThrowsArgumentOutOfRange(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                new[] { new BouquetLine(1, quantity) }, Prices, 0));
    }

    [Fact]
    public void CompositionPrice_NegativePackaging_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                new[] { new BouquetLine(1, 1) }, Prices, -1));
    }

    [Fact]
    public void CompositionPrice_NegativeFlowerPrice_ThrowsArgumentOutOfRange()
    {
        var prices = new Dictionary<long, long> { [1] = -1 };

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                new[] { new BouquetLine(1, 1) }, prices, 0));
    }

    [Fact]
    public void CompositionPrice_UnknownFlower_ThrowsInvalidOperation()
    {
        Assert.Throws<InvalidOperationException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                new[] { new BouquetLine(99, 1) }, Prices, 0));
    }

    [Fact]
    public void CompositionPrice_NullArguments_ThrowArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(null!, Prices, 0));
        Assert.Throws<ArgumentNullException>(() =>
            BouquetPriceEngine.CompositionPriceKopecks(
                Array.Empty<BouquetLine>(), null!, 0));
    }

    [Fact]
    public void CustomPrice_ExpiringBatchesFirst_AndPackagingAdded()
    {
        var offers = new[]
        {
            Offer(2, 1, 10, new DateOnly(2026, 12, 25), 150_00),
            Offer(1, 1, 5, new DateOnly(2026, 12, 19), 120_00),
        };

        long? price = BouquetPriceEngine.CustomPriceKopecks(
            new[] { new BouquetLine(1, 7) }, offers, 120_00);

        // 5 × 120,00 + 2 × 150,00 + 120,00 = 1 020,00
        Assert.Equal(1_020_00, price);
    }

    [Fact]
    public void CustomPrice_ExactStock_ConsumesBatchesSequentially()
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
    public void CustomPrice_SameExpiry_LowerBatchIdFirst_NotLowerPrice()
    {
        DateOnly expires = new(2026, 12, 25);
        var offers = new[]
        {
            Offer(2, 1, 1, expires, 100_00),
            Offer(1, 1, 1, expires, 200_00),
        };

        long? price = BouquetPriceEngine.CustomPriceKopecks(
            new[] { new BouquetLine(1, 1) }, offers, 0);

        Assert.Equal(200_00, price);
    }

    [Fact]
    public void CustomPrice_NotEnoughTotalStock_ReturnsNull()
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

        long? price = BouquetPriceEngine.CustomPriceKopecks(
            new[] { new BouquetLine(1, 2), new BouquetLine(2, 3) }, offers, 120_00);

        Assert.Equal(600_00, price);
    }

    [Fact]
    public void CustomPrice_MissingSecondFlower_ReturnsNull()
    {
        var offers = new[] { Offer(1, 1, 5, new DateOnly(2026, 12, 19), 120_00) };

        Assert.Null(BouquetPriceEngine.CustomPriceKopecks(
            new[] { new BouquetLine(1, 2), new BouquetLine(2, 1) }, offers, 0));
    }

    [Fact]
    public void CustomPrice_ZeroRemainingOffers_AreIgnored()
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
    public void CustomPrice_EmptyComposition_ReturnsPackagingOnly()
    {
        Assert.Equal(
            120_00,
            BouquetPriceEngine.CustomPriceKopecks(
                Array.Empty<BouquetLine>(), Array.Empty<StockOffer>(), 120_00));
        Assert.Equal(
            0,
            BouquetPriceEngine.CustomPriceKopecks(
                Array.Empty<BouquetLine>(), Array.Empty<StockOffer>(), 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CustomPrice_NonPositiveQuantity_ThrowsArgumentOutOfRange(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CustomPriceKopecks(
                new[] { new BouquetLine(1, quantity) },
                Array.Empty<StockOffer>(),
                0));
    }

    [Fact]
    public void CustomPrice_NegativePackaging_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CustomPriceKopecks(
                Array.Empty<BouquetLine>(), Array.Empty<StockOffer>(), -1));
    }

    [Fact]
    public void CustomPrice_NegativeUnitPrice_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BouquetPriceEngine.CustomPriceKopecks(
                new[] { new BouquetLine(1, 1) },
                new[] { Offer(1, 1, 5, new DateOnly(2026, 12, 25), -1) },
                0));
    }

    [Fact]
    public void CustomPrice_NullArguments_ThrowArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            BouquetPriceEngine.CustomPriceKopecks(
                null!, Array.Empty<StockOffer>(), 0));
        Assert.Throws<ArgumentNullException>(() =>
            BouquetPriceEngine.CustomPriceKopecks(
                Array.Empty<BouquetLine>(), null!, 0));
    }

    [Fact]
    public void BuildOffers_FiltersZeroRemainingExpiredAndUnknown_AndAppliesDiscount()
    {
        var flowers = new Dictionary<long, Flower>
        {
            [1] = new Flower
            {
                Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
            },
        };
        DateOnly today = new(2026, 12, 18);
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
        StockOffer discounted = Assert.Single(offers, o => o.BatchId == 1);
        Assert.Equal(1, discounted.FlowerId);
        Assert.Equal(5, discounted.Remaining);
        Assert.Equal(new DateOnly(2026, 12, 19), discounted.ExpiresOn);
        Assert.Equal(120_00, discounted.UnitPriceKopecks);

        StockOffer fresh = Assert.Single(offers, o => o.BatchId == 2);
        Assert.Equal(10, fresh.Remaining);
        Assert.Equal(150_00, fresh.UnitPriceKopecks);
    }

    [Fact]
    public void BuildOffers_ExpiresToday_IsStillOffered()
    {
        var flowers = new Dictionary<long, Flower>
        {
            [1] = new Flower
            {
                Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
            },
        };
        DateOnly today = new(2026, 12, 18);
        var batches = new[]
        {
            new FlowerBatch { Id = 1, FlowerId = 1, Remaining = 5, ExpiresOn = today },
            new FlowerBatch { Id = 2, FlowerId = 1, Remaining = 5, ExpiresOn = today.AddDays(-1) },
        };

        StockOffer offer = Assert.Single(BouquetPriceEngine.BuildOffers(
            batches, flowers, today, ShelfPolicy.Default));

        Assert.Equal(1, offer.BatchId);
        Assert.Equal(120_00, offer.UnitPriceKopecks);
    }

    [Fact]
    public void BuildOffers_WithCustomPolicy_AppliesThresholdsAndPercent()
    {
        var flowers = new Dictionary<long, Flower>
        {
            [1] = new Flower
            {
                Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
            },
        };
        var batches = new[]
        {
            new FlowerBatch
            {
                Id = 1, FlowerId = 1, Remaining = 5, ExpiresOn = new DateOnly(2026, 12, 21),
            },
        };
        var policy = new ShelfPolicy(5, 4, 10);

        StockOffer offer = Assert.Single(BouquetPriceEngine.BuildOffers(
            batches, flowers, new DateOnly(2026, 12, 18), policy));

        Assert.Equal(135_00, offer.UnitPriceKopecks);
    }

    [Fact]
    public void BuildOffers_ZeroDiscountPercent_UsesOriginalPrice()
    {
        var flowers = new Dictionary<long, Flower>
        {
            [1] = new Flower
            {
                Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
            },
        };
        var batches = new[]
        {
            new FlowerBatch
            {
                Id = 1, FlowerId = 1, Remaining = 5, ExpiresOn = new DateOnly(2026, 12, 19),
            },
        };

        StockOffer offer = Assert.Single(BouquetPriceEngine.BuildOffers(
            batches, flowers, new DateOnly(2026, 12, 18), new ShelfPolicy(3, 2, 0)));

        Assert.Equal(150_00, offer.UnitPriceKopecks);
    }

    [Fact]
    public void BuildOffers_NullArguments_ThrowArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => BouquetPriceEngine.BuildOffers(
            null!,
            new Dictionary<long, Flower>(),
            new DateOnly(2026, 12, 18),
            ShelfPolicy.Default));
        Assert.Throws<ArgumentNullException>(() => BouquetPriceEngine.BuildOffers(
            Array.Empty<FlowerBatch>(),
            null!,
            new DateOnly(2026, 12, 18),
            ShelfPolicy.Default));
        Assert.Throws<ArgumentNullException>(() => BouquetPriceEngine.BuildOffers(
            Array.Empty<FlowerBatch>(),
            new Dictionary<long, Flower>(),
            new DateOnly(2026, 12, 18),
            null!));
    }
}
