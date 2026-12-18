using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Уценка и статусы партии: все ветки срока (свежий, скоро завянет,
/// уценка, завял), границы порогов, приоритет статусов, округление
/// цены со скидкой и отказы на недопустимых аргументах.
/// </summary>
public class DiscountEngineTests
{
    private static readonly DateOnly Expires = new(2026, 12, 10);

    private static readonly ShelfPolicy Policy = ShelfPolicy.Default;

    [Fact]
    public void Fresh_AboveWarningThreshold_NoDiscount()
    {
        BatchShelfState state = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 5), Policy);

        Assert.Equal(6, state.DaysLeft);
        Assert.Equal(ShelfStatus.Fresh, state.Status);
        Assert.Equal(0, state.DiscountPercent);
        Assert.Equal(150_00, state.PriceKopecks);
        Assert.Equal(150_00, state.FinalPriceKopecks);
        Assert.False(state.IsExpired);
        Assert.False(state.IsDiscounted);
        Assert.False(state.IsExpiringSoon);
    }

    [Fact]
    public void ExpiringSoon_AtWarningBoundary()
    {
        // Дней до завядания 3 — ровно порог warning_days, уценка (2) ещё не действует.
        BatchShelfState state = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 8), Policy);

        Assert.Equal(3, state.DaysLeft);
        Assert.Equal(ShelfStatus.ExpiringSoon, state.Status);
        Assert.Equal(0, state.DiscountPercent);
        Assert.Equal(150_00, state.FinalPriceKopecks);
        Assert.True(state.IsExpiringSoon);
        Assert.False(state.IsDiscounted);
    }

    [Fact]
    public void Discounted_AtDiscountBoundary()
    {
        // Дней 2 — ровно порог discount_days.
        BatchShelfState state = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 9), Policy);

        Assert.Equal(2, state.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, state.Status);
        Assert.Equal(20, state.DiscountPercent);
        Assert.Equal(150_00, state.PriceKopecks);
        Assert.Equal(120_00, state.FinalPriceKopecks);
        Assert.True(state.IsDiscounted);
        Assert.True(state.IsExpiringSoon);
    }

    [Fact]
    public void Discounted_LastFreshDay()
    {
        BatchShelfState state = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 10), Policy);

        Assert.Equal(1, state.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, state.Status);
        Assert.Equal(120_00, state.FinalPriceKopecks);
    }

    [Fact]
    public void Expired_OnDayAfterExpiry_DaysLeftZero()
    {
        BatchShelfState state = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 11), Policy);

        Assert.Equal(0, state.DaysLeft);
        Assert.Equal(ShelfStatus.Expired, state.Status);
        Assert.Equal(0, state.DiscountPercent);
        Assert.Equal(150_00, state.FinalPriceKopecks);
        Assert.True(state.IsExpired);
        Assert.False(state.IsDiscounted);
        Assert.False(state.IsExpiringSoon);
    }

    [Fact]
    public void Expired_LongAgo_DaysLeftNegative()
    {
        BatchShelfState state = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 15), Policy);

        Assert.Equal(-4, state.DaysLeft);
        Assert.Equal(ShelfStatus.Expired, state.Status);
    }

    [Fact]
    public void DiscountPercentZero_NeverDiscounted_ExpiringSoonInstead()
    {
        var policy = new ShelfPolicy(3, 2, 0);

        BatchShelfState onDiscountDay = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 9), policy);
        BatchShelfState lastDay = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 10), policy);

        Assert.Equal(ShelfStatus.ExpiringSoon, onDiscountDay.Status);
        Assert.Equal(0, onDiscountDay.DiscountPercent);
        Assert.Equal(150_00, onDiscountDay.FinalPriceKopecks);
        Assert.Equal(ShelfStatus.ExpiringSoon, lastDay.Status);
    }

    [Fact]
    public void DiscountDaysGreaterThanWarningDays_DiscountStartsEarlier()
    {
        var policy = new ShelfPolicy(2, 5, 15);
        // Дней 4: больше порога предупреждения, но не больше порога уценки.
        BatchShelfState state = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 7), policy);

        Assert.Equal(4, state.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, state.Status);
        Assert.Equal(15, state.DiscountPercent);
        Assert.Equal(127_50, state.FinalPriceKopecks);
    }

    [Fact]
    public void WarningDaysZero_OnlyLastDayIsWarning_UnlessDiscounted()
    {
        var policy = new ShelfPolicy(0, 0, 20);

        BatchShelfState lastDay = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 10), policy);
        BatchShelfState expired = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 12, 11), policy);

        Assert.Equal(ShelfStatus.Fresh, lastDay.Status);
        Assert.Equal(ShelfStatus.Expired, expired.Status);
    }

    [Fact]
    public void LargeDaysLeft_IsFresh()
    {
        BatchShelfState state = DiscountEngine.Evaluate(150_00, Expires, new DateOnly(2026, 11, 1), Policy);

        Assert.Equal(40, state.DaysLeft);
        Assert.Equal(ShelfStatus.Fresh, state.Status);
    }

    [Theory]
    [InlineData(150_00, 20, 120_00)]
    [InlineData(150_00, 0, 150_00)]
    [InlineData(150_00, 90, 15_00)]
    [InlineData(1, 20, 1)]          // 0,8 копейки → 1
    [InlineData(5, 50, 3)]          // 2,5 копейки → 3 (половина от нуля вверх)
    [InlineData(7, 20, 6)]          // 5,6 копейки → 6
    [InlineData(0, 20, 0)]
    [InlineData(999, 10, 899)]      // 899,1 → 899
    [InlineData(9955, 10, 8960)]    // 8959,5 → 8960
    public void PriceWithDiscount_RoundsHalfAwayFromZero(long priceKopecks, int percent, long expected)
    {
        Assert.Equal(expected, DiscountEngine.PriceWithDiscount(priceKopecks, percent));
    }

    [Fact]
    public void PriceWithDiscount_NegativePrice_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DiscountEngine.PriceWithDiscount(-1, 10));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(91)]
    public void PriceWithDiscount_PercentOutOfRange_Throws(int percent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DiscountEngine.PriceWithDiscount(100, percent));
    }

    [Fact]
    public void Evaluate_NegativePrice_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => DiscountEngine.Evaluate(-1, Expires, new DateOnly(2026, 12, 5), Policy));
    }

    [Fact]
    public void Evaluate_NullPolicy_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => DiscountEngine.Evaluate(100, Expires, new DateOnly(2026, 12, 5), null!));
    }
}
