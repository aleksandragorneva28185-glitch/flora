using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>Разбор суммы из ввода: рубли с копейками → целые копейки.</summary>
public class MoneyParserTests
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
    [InlineData("12 345", 12345_00)]
    public void TryParse_Valid_ReturnsKopecks(string text, long expected)
    {
        Assert.True(MoneyParser.TryParse(text, out long kopecks));
        Assert.Equal(expected, kopecks);
    }

    [Fact]
    public void TryParse_HalfKopeck_RoundsAwayFromZero()
    {
        Assert.True(MoneyParser.TryParse("0,005", out long kopecks));
        Assert.Equal(1, kopecks);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("12,34,56")]
    [InlineData("-5")]
    [InlineData("-0,01")]
    [InlineData("1 2 3")]
    [InlineData("1 0000")]
    [InlineData("1,5 0")]
    [InlineData("1  000")]
    public void TryParse_Invalid_ReturnsFalse(string? text)
    {
        Assert.False(MoneyParser.TryParse(text, out _));
    }

    [Fact]
    public void TryParse_TooLarge_ReturnsFalse()
    {
        Assert.False(MoneyParser.TryParse("999999999999999999", out _));
    }
}
