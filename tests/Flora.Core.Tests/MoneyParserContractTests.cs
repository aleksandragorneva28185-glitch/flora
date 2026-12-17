using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт MoneyParser шага 3: разбор суммы из ввода в целые копейки,
/// округление половины от нуля, отказы и защита от переполнения long.
/// </summary>
public class MoneyParserContractTests
{
    [Theory]
    [InlineData("150", 150_00)]
    [InlineData("150,50", 150_50)]
    [InlineData("150.50", 150_50)]
    [InlineData("0", 0)]
    [InlineData("0,05", 5)]
    [InlineData("1 000,00", 1000_00)]
    [InlineData("1\u00A0000,00", 1000_00)]
    [InlineData("  250,5  ", 250_50)]
    public void TryParse_ValidAmounts_ReturnsKopecks(string text, long expected)
    {
        bool parsed = MoneyParser.TryParse(text, out long kopecks);

        Assert.True(parsed);
        Assert.Equal(expected, kopecks);
    }

    [Theory]
    [InlineData("0,005", 1)]
    [InlineData("0,004", 0)]
    [InlineData("0,006", 1)]
    public void TryParse_RoundingHalfAndNearHalf_ReturnsExpectedKopecks(
        string text, long expected)
    {
        bool parsed = MoneyParser.TryParse(text, out long kopecks);

        Assert.True(parsed);
        Assert.Equal(expected, kopecks);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("12,34,56")]
    [InlineData("-5")]
    [InlineData("-0,01")]
    public void TryParse_InvalidInput_ReturnsFalse(string? text)
    {
        Assert.False(MoneyParser.TryParse(text, out _));
    }

    [Fact]
    public void TryParse_TooLargeForLongKopecks_ReturnsFalse()
    {
        Assert.False(MoneyParser.TryParse("999999999999999999", out _));
    }

    [Fact]
    public void TryParse_EquivalentAmounts_ReturnSameKopecks()
    {
        Assert.True(MoneyParser.TryParse("1,5", out long shortForm));
        Assert.True(MoneyParser.TryParse("1,50", out long longForm));

        Assert.Equal(150, shortForm);
        Assert.Equal(shortForm, longForm);
    }
}
