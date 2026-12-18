using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт BouquetPriceEngine.AvailableByFlower шага 7: суммарный
/// остаток по цветку для лимита конструктора, пропуск неположительных
/// остатков, пустой список и null.
/// </summary>
public class BuilderPriceContractTests
{
    private static StockOffer Offer(long batchId, long flowerId, int remaining) =>
        new(batchId, flowerId, remaining, new DateOnly(2026, 12, 25), 100_00);

    [Fact]
    public void AvailableByFlower_SumsBatchesOfSameFlower_AndKeepsSeparateFlowers()
    {
        var offers = new[]
        {
            Offer(1, 1, 1),
            Offer(2, 1, 4),
            Offer(3, 2, 7),
            Offer(4, 3, 3),
        };

        IReadOnlyDictionary<long, int> available =
            BouquetPriceEngine.AvailableByFlower(offers);

        Assert.Equal(3, available.Count);
        Assert.Equal(5, available[1]);
        Assert.Equal(7, available[2]);
        Assert.Equal(3, available[3]);
    }

    [Fact]
    public void AvailableByFlower_SkipsZeroAndNegativeRemaining()
    {
        var offers = new[]
        {
            Offer(1, 1, 5),
            Offer(2, 1, 0),
            Offer(3, 2, -3),
            Offer(4, 3, 4),
            Offer(5, 4, -1),
        };

        IReadOnlyDictionary<long, int> available =
            BouquetPriceEngine.AvailableByFlower(offers);

        Assert.Equal(2, available.Count);
        Assert.Equal(5, available[1]);
        Assert.Equal(4, available[3]);
        Assert.False(available.ContainsKey(2));
        Assert.False(available.ContainsKey(4));
    }

    [Fact]
    public void AvailableByFlower_EmptyOffers_ReturnsEmptyDictionary()
    {
        IReadOnlyDictionary<long, int> available =
            BouquetPriceEngine.AvailableByFlower(Array.Empty<StockOffer>());

        Assert.Empty(available);
    }

    [Fact]
    public void AvailableByFlower_OnlyNonPositiveRemaining_ReturnsEmptyDictionary()
    {
        var offers = new[]
        {
            Offer(1, 1, 0),
            Offer(2, 2, -5),
        };

        Assert.Empty(BouquetPriceEngine.AvailableByFlower(offers));
    }

    [Fact]
    public void AvailableByFlower_NullOffers_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => BouquetPriceEngine.AvailableByFlower(null!));
    }
}
