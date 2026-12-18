using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Сроки годности: «годен до» включает день поступления,
/// «дней до завядания» — включая сегодняшний.
/// </summary>
public class ShelfLifeEngineTests
{
    [Fact]
    public void ExpiresOn_SevenDays_IncludesArrivalDay()
    {
        // Поступил 1-го, срок 7 дней → свежий 1–7, годен до 7-го.
        Assert.Equal(
            new DateOnly(2026, 12, 7),
            ShelfLifeEngine.ExpiresOn(new DateOnly(2026, 12, 1), 7));
    }

    [Fact]
    public void ExpiresOn_OneDay_IsArrivalDay()
    {
        Assert.Equal(
            new DateOnly(2026, 12, 1),
            ShelfLifeEngine.ExpiresOn(new DateOnly(2026, 12, 1), 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ExpiresOn_NonPositiveShelfLife_Throws(int shelfLifeDays)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ShelfLifeEngine.ExpiresOn(new DateOnly(2026, 12, 1), shelfLifeDays));
    }

    [Fact]
    public void DaysLeft_LastDay_IsOne()
    {
        Assert.Equal(1, ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 7)));
    }

    [Fact]
    public void DaysLeft_NextDay_IsZero()
    {
        Assert.Equal(0, ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 8)));
    }

    [Fact]
    public void DaysLeft_MiddleOfTerm_IsPositive()
    {
        Assert.Equal(3, ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 5)));
    }

    [Fact]
    public void DaysLeft_LongExpired_IsNegative()
    {
        Assert.Equal(-2, ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 10)));
    }
}
