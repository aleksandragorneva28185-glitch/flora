using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт ShelfLifeEngine шага 4: срок N дней включает день поступления,
/// DaysLeft считает включая сегодняшний день, даты — только аргументы.
/// </summary>
public class ShelfLifeEngineContractTests
{
    [Theory]
    [InlineData(2026, 12, 1, 1, 2026, 12, 1)]      // срок 1 день = день поступления
    [InlineData(2026, 11, 29, 4, 2026, 12, 2)]     // переход через границу месяца
    [InlineData(2026, 12, 31, 2, 2027, 1, 1)]      // переход через границу года
    [InlineData(2028, 2, 28, 2, 2028, 2, 29)]      // високосный февраль 2028
    [InlineData(2028, 2, 28, 3, 2028, 3, 1)]       // високосный февраль → март
    [InlineData(2027, 2, 28, 2, 2027, 3, 1)]       // невисокосный февраль
    [InlineData(2026, 12, 1, 365, 2027, 11, 30)]   // большой срок
    public void ExpiresOn_DateBoundaries_IncludeArrivalDay(
        int year, int month, int day, int shelfLifeDays,
        int expectedYear, int expectedMonth, int expectedDay)
    {
        DateOnly arrivedOn = new(year, month, day);
        DateOnly expected = new(expectedYear, expectedMonth, expectedDay);

        Assert.Equal(expected, ShelfLifeEngine.ExpiresOn(arrivedOn, shelfLifeDays));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ExpiresOn_NonPositiveShelfLife_ThrowsArgumentOutOfRange(int shelfLifeDays)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ShelfLifeEngine.ExpiresOn(new DateOnly(2026, 12, 1), shelfLifeDays));
    }

    [Fact]
    public void DaysLeft_FreshBeforeExpiry_CountsIncludingToday()
    {
        Assert.Equal(
            6,
            ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 5)));
    }

    [Fact]
    public void DaysLeft_LastFreshDay_IsOne()
    {
        Assert.Equal(
            1,
            ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10)));
    }

    [Fact]
    public void DaysLeft_DayAfterExpiry_IsZero()
    {
        Assert.Equal(
            0,
            ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 11)));
    }

    [Fact]
    public void DaysLeft_Overdue_IsNegative()
    {
        Assert.Equal(
            -1,
            ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12)));
        Assert.Equal(
            -4,
            ShelfLifeEngine.DaysLeft(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 15)));
    }

    [Theory]
    [InlineData(2026, 12, 1, 7)]
    [InlineData(2026, 12, 31, 1)]
    [InlineData(2028, 2, 28, 2)]
    [InlineData(2028, 2, 28, 3)]
    [InlineData(2026, 11, 29, 4)]
    public void ExpiresOn_ThenDaysLeft_OnArrivalDay_EqualsShelfLife(
        int year, int month, int day, int shelfLifeDays)
    {
        DateOnly arrivedOn = new(year, month, day);

        DateOnly expiresOn = ShelfLifeEngine.ExpiresOn(arrivedOn, shelfLifeDays);

        Assert.Equal(shelfLifeDays, ShelfLifeEngine.DaysLeft(expiresOn, arrivedOn));
    }
}
