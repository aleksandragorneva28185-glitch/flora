using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт DiscountEngine шага 5: приоритет статусов, границы порогов,
/// флаги состояния, уценка при discount_days > warning_days, нулевой
/// процент и нулевые пороги, округление цены и отказы на аргументах.
/// </summary>
public class DiscountEngineContractTests
{
    private static readonly DateOnly Expires = new(2026, 12, 10);

    [Theory]
    [InlineData(2026, 12, 5, 6, ShelfStatus.Fresh, 0, 150_00, false, false, false)]
    [InlineData(2026, 12, 7, 4, ShelfStatus.Fresh, 0, 150_00, false, false, false)]
    [InlineData(2026, 12, 8, 3, ShelfStatus.ExpiringSoon, 0, 150_00, false, false, true)]
    [InlineData(2026, 12, 9, 2, ShelfStatus.Discounted, 20, 120_00, false, true, true)]
    [InlineData(2026, 12, 10, 1, ShelfStatus.Discounted, 20, 120_00, false, true, true)]
    [InlineData(2026, 12, 11, 0, ShelfStatus.Expired, 0, 150_00, true, false, false)]
    [InlineData(2026, 12, 15, -4, ShelfStatus.Expired, 0, 150_00, true, false, false)]
    public void Evaluate_AllStatusBranches_WithThresholdsAndFlags(
        int year, int month, int day,
        int expectedDays, ShelfStatus expectedStatus,
        int expectedDiscountPercent, long expectedFinalPrice,
        bool expectedExpired, bool expectedDiscounted, bool expectedExpiringSoon)
    {
        BatchShelfState state = DiscountEngine.Evaluate(
            150_00, Expires, new DateOnly(year, month, day), ShelfPolicy.Default);

        Assert.Equal(expectedDays, state.DaysLeft);
        Assert.Equal(expectedStatus, state.Status);
        Assert.Equal(expectedDiscountPercent, state.DiscountPercent);
        Assert.Equal(150_00, state.PriceKopecks);
        Assert.Equal(expectedFinalPrice, state.FinalPriceKopecks);
        Assert.Equal(expectedExpired, state.IsExpired);
        Assert.Equal(expectedDiscounted, state.IsDiscounted);
        Assert.Equal(expectedExpiringSoon, state.IsExpiringSoon);
    }

    [Fact]
    public void Evaluate_DiscountDaysGreaterThanWarningDays_DiscountStartsEarlier()
    {
        var policy = new ShelfPolicy(2, 5, 15);

        BatchShelfState discountAtFiveDays = DiscountEngine.Evaluate(
            150_00, Expires, new DateOnly(2026, 12, 6), policy); // дней 5
        BatchShelfState freshAtSixDays = DiscountEngine.Evaluate(
            150_00, Expires, new DateOnly(2026, 12, 5), policy); // дней 6

        Assert.Equal(5, discountAtFiveDays.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, discountAtFiveDays.Status);
        Assert.Equal(15, discountAtFiveDays.DiscountPercent);
        Assert.Equal(127_50, discountAtFiveDays.FinalPriceKopecks);

        Assert.Equal(6, freshAtSixDays.DaysLeft);
        Assert.Equal(ShelfStatus.Fresh, freshAtSixDays.Status);
        Assert.Equal(150_00, freshAtSixDays.FinalPriceKopecks);
    }

    [Fact]
    public void Evaluate_DiscountPercentZero_NeverDiscounted()
    {
        var policy = new ShelfPolicy(3, 2, 0);

        BatchShelfState atDiscountThreshold = DiscountEngine.Evaluate(
            150_00, Expires, new DateOnly(2026, 12, 9), policy); // дней 2
        BatchShelfState lastDay = DiscountEngine.Evaluate(
            150_00, Expires, new DateOnly(2026, 12, 10), policy); // дней 1
        BatchShelfState expired = DiscountEngine.Evaluate(
            150_00, Expires, new DateOnly(2026, 12, 11), policy); // дней 0

        Assert.Equal(ShelfStatus.ExpiringSoon, atDiscountThreshold.Status);
        Assert.Equal(0, atDiscountThreshold.DiscountPercent);
        Assert.Equal(150_00, atDiscountThreshold.FinalPriceKopecks);
        Assert.Equal(ShelfStatus.ExpiringSoon, lastDay.Status);
        Assert.Equal(0, lastDay.DiscountPercent);
        Assert.Equal(150_00, lastDay.FinalPriceKopecks);
        Assert.Equal(ShelfStatus.Expired, expired.Status);
    }

    [Fact]
    public void Evaluate_ZeroThresholds_LastDayIsFresh_NextDayIsExpired()
    {
        var policy = new ShelfPolicy(0, 0, 20);

        BatchShelfState lastDay = DiscountEngine.Evaluate(
            150_00, Expires, new DateOnly(2026, 12, 10), policy); // дней 1
        BatchShelfState nextDay = DiscountEngine.Evaluate(
            150_00, Expires, new DateOnly(2026, 12, 11), policy); // дней 0

        Assert.Equal(1, lastDay.DaysLeft);
        Assert.Equal(ShelfStatus.Fresh, lastDay.Status);
        Assert.Equal(0, lastDay.DiscountPercent);
        Assert.Equal(150_00, lastDay.FinalPriceKopecks);
        Assert.Equal(0, nextDay.DaysLeft);
        Assert.Equal(ShelfStatus.Expired, nextDay.Status);
    }

    [Fact]
    public void Evaluate_ZeroPrice_IsAllowedAndFinalPriceStaysZero()
    {
        BatchShelfState discounted = DiscountEngine.Evaluate(
            0, Expires, new DateOnly(2026, 12, 9), ShelfPolicy.Default);

        Assert.Equal(ShelfStatus.Discounted, discounted.Status);
        Assert.Equal(20, discounted.DiscountPercent);
        Assert.Equal(0, discounted.PriceKopecks);
        Assert.Equal(0, discounted.FinalPriceKopecks);
    }

    [Fact]
    public void Evaluate_NegativePrice_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DiscountEngine.Evaluate(
                -1, Expires, new DateOnly(2026, 12, 5), ShelfPolicy.Default));
    }

    [Fact]
    public void Evaluate_NullPolicy_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => DiscountEngine.Evaluate(
                150_00, Expires, new DateOnly(2026, 12, 5), null!));
    }

    [Theory]
    [InlineData(150_00, 20, 120_00)]
    [InlineData(150_00, 10, 135_00)]
    [InlineData(150_00, 90, 15_00)]
    [InlineData(150_00, 0, 150_00)]
    [InlineData(5, 50, 3)]
    [InlineData(1, 20, 1)]
    [InlineData(9955, 10, 8960)]
    [InlineData(7, 20, 6)]
    [InlineData(0, 90, 0)]
    [InlineData(123, 0, 123)]
    public void PriceWithDiscount_Contracts_RoundsHalfAwayFromZero(
        long priceKopecks, int discountPercent, long expected)
    {
        Assert.Equal(expected, DiscountEngine.PriceWithDiscount(priceKopecks, discountPercent));
    }

    [Fact]
    public void PriceWithDiscount_NegativePrice_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DiscountEngine.PriceWithDiscount(-1, 10));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-100)]
    [InlineData(91)]
    [InlineData(100)]
    public void PriceWithDiscount_PercentOutOfRange_ThrowsArgumentOutOfRangeException(
        int discountPercent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DiscountEngine.PriceWithDiscount(150_00, discountPercent));
    }
}
