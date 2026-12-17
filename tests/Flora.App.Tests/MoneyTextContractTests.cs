using Flora.App.Presentation;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт MoneyText на границах: копейки, разряды через NBSP,
/// типографский минус, предельные значения long.
/// </summary>
public class MoneyTextContractTests
{
    [Fact]
    public void Format_Zero_ReturnsZeroRubles()
    {
        Assert.Equal("0,00 ₽", MoneyText.Format(0));
    }

    [Fact]
    public void Format_FiveKopecks_ReturnsZeroRublesAndFiveCents()
    {
        Assert.Equal("0,05 ₽", MoneyText.Format(5));
    }

    [Fact]
    public void Format_NinetyNineKopecks_ReturnsZeroRublesAndNinetyNineCents()
    {
        Assert.Equal("0,99 ₽", MoneyText.Format(99));
    }

    [Fact]
    public void Format_OneHundredKopecks_ReturnsOneRuble()
    {
        Assert.Equal("1,00 ₽", MoneyText.Format(100));
    }

    [Fact]
    public void Format_999Rubles99Kopecks_ReturnsNumberWithoutGrouping()
    {
        Assert.Equal("999,99 ₽", MoneyText.Format(999_99));
    }

    [Fact]
    public void Format_1000Rubles_UsesNonBreakingSpaceGrouping()
    {
        Assert.Equal("1\u00A0000,00 ₽", MoneyText.Format(1_000_00));
    }

    [Fact]
    public void Format_1000000Rubles_UsesNonBreakingSpaceGrouping()
    {
        Assert.Equal("1\u00A0000\u00A0000,00 ₽", MoneyText.Format(1_000_000_00));
    }

    [Fact]
    public void Format_Negative150Rubles_UsesTypographicMinus()
    {
        Assert.Equal("\u2212150,00 ₽", MoneyText.Format(-150_00));
    }

    [Fact]
    public void Format_LongMaxValue_FormatsGroupedRublesAndCents()
    {
        Assert.Equal(
            "92\u00A0233\u00A0720\u00A0368\u00A0547\u00A0758,07 ₽",
            MoneyText.Format(long.MaxValue));
    }

    [Fact]
    public void Format_LongMinValue_UsesTypographicMinus_WithoutOverflow()
    {
        Assert.Equal(
            "\u221292\u00A0233\u00A0720\u00A0368\u00A0547\u00A0758,08 ₽",
            MoneyText.Format(long.MinValue));
    }
}
