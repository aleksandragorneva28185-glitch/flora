using Flora.App.Presentation;
using Xunit;

namespace Flora.App.Tests;

/// <summary>Формат денег: копейки → рубли, NBSP между разрядами, минус U+2212.</summary>
public class MoneyTextTests
{
    [Fact]
    public void Format_Zero_IsZeroRubles()
    {
        Assert.Equal("0,00 ₽", MoneyText.Format(0));
    }

    [Fact]
    public void Format_Kopecks_IsCentsAfterComma()
    {
        Assert.Equal("0,05 ₽", MoneyText.Format(5));
        Assert.Equal("1,50 ₽", MoneyText.Format(1_50));
        Assert.Equal("123,45 ₽", MoneyText.Format(123_45));
    }

    [Fact]
    public void Format_Thousands_UseNonBreakingSpace()
    {
        Assert.Equal("2\u00A0500,00 ₽", MoneyText.Format(2_500_00));
        Assert.Equal("1\u00A0234\u00A0567,89 ₽", MoneyText.Format(123_456_789));
    }

    [Fact]
    public void Format_Negative_UsesTypographicMinus()
    {
        Assert.Equal("\u2212150,00 ₽", MoneyText.Format(-150_00));
    }
}
