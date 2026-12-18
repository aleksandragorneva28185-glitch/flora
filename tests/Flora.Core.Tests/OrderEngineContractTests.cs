using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Контракт OrderEngine шага 8: все 25 пар переходов статусов,
/// просрочка по всем статусам и границам дат, сумма заказа с доставкой,
/// без доставки, с неизвестной ценой и недопустимыми аргументами.
/// </summary>
public class OrderEngineContractTests
{
    [Theory]
    [InlineData(OrderStatus.New, OrderStatus.New, false)]
    [InlineData(OrderStatus.New, OrderStatus.InProgress, true)]
    [InlineData(OrderStatus.New, OrderStatus.Ready, false)]
    [InlineData(OrderStatus.New, OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.New, OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.InProgress, OrderStatus.New, false)]
    [InlineData(OrderStatus.InProgress, OrderStatus.InProgress, false)]
    [InlineData(OrderStatus.InProgress, OrderStatus.Ready, true)]
    [InlineData(OrderStatus.InProgress, OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.InProgress, OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Ready, OrderStatus.New, false)]
    [InlineData(OrderStatus.Ready, OrderStatus.InProgress, false)]
    [InlineData(OrderStatus.Ready, OrderStatus.Ready, false)]
    [InlineData(OrderStatus.Ready, OrderStatus.Delivered, true)]
    [InlineData(OrderStatus.Ready, OrderStatus.Cancelled, true)]
    [InlineData(OrderStatus.Delivered, OrderStatus.New, false)]
    [InlineData(OrderStatus.Delivered, OrderStatus.InProgress, false)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Ready, false)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Cancelled, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.New, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.InProgress, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Ready, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Cancelled, false)]
    public void CanTransition_AllStatusPairs_ReturnsExpected(
        OrderStatus from, OrderStatus to, bool expected)
    {
        Assert.Equal(expected, OrderEngine.CanTransition(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.New, -1)]
    [InlineData(OrderStatus.New, -10)]
    [InlineData(OrderStatus.InProgress, -1)]
    [InlineData(OrderStatus.InProgress, -10)]
    public void IsOverdue_ActiveStatuses_PastDue_IsTrue(OrderStatus status, int dayOffset)
    {
        DateOnly today = new(2026, 12, 18);

        Assert.True(OrderEngine.IsOverdue(status, today.AddDays(dayOffset), today));
    }

    [Theory]
    [InlineData(OrderStatus.New, 0)]
    [InlineData(OrderStatus.New, 1)]
    [InlineData(OrderStatus.InProgress, 0)]
    [InlineData(OrderStatus.InProgress, 1)]
    public void IsOverdue_ActiveStatuses_TodayOrFuture_IsFalse(OrderStatus status, int dayOffset)
    {
        DateOnly today = new(2026, 12, 18);

        Assert.False(OrderEngine.IsOverdue(status, today.AddDays(dayOffset), today));
    }

    [Theory]
    [InlineData(OrderStatus.Ready)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void IsOverdue_FinishedStatuses_PastDue_IsFalse(OrderStatus status)
    {
        DateOnly today = new(2026, 12, 18);

        Assert.False(OrderEngine.IsOverdue(status, new DateOnly(2026, 12, 1), today));
    }

    [Fact]
    public void TotalKopecks_WithoutDelivery_ReturnsBouquetPriceOnly()
    {
        Assert.Equal(2_500_00, OrderEngine.TotalKopecks(2_500_00, false, 350_00));
        Assert.Equal(0, OrderEngine.TotalKopecks(0, false, 350_00));
    }

    [Fact]
    public void TotalKopecks_WithDelivery_AddsDeliveryCost()
    {
        Assert.Equal(2_850_00, OrderEngine.TotalKopecks(2_500_00, true, 350_00));
        Assert.Equal(2_500_00, OrderEngine.TotalKopecks(2_500_00, true, 0));
        Assert.Equal(350_00, OrderEngine.TotalKopecks(0, true, 350_00));
    }

    [Fact]
    public void TotalKopecks_NullBouquetPrice_ReturnsNull()
    {
        Assert.Null(OrderEngine.TotalKopecks(null, false, 0));
        Assert.Null(OrderEngine.TotalKopecks(null, true, 350_00));
        Assert.Null(OrderEngine.TotalKopecks(null, false, 100_00));
    }

    [Fact]
    public void TotalKopecks_NegativeBouquetPrice_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OrderEngine.TotalKopecks(-1, false, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OrderEngine.TotalKopecks(-1, true, 350_00));
    }

    [Fact]
    public void TotalKopecks_NegativeDeliveryCost_ThrowsEvenWhenDeliveryNotNeeded()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OrderEngine.TotalKopecks(100_00, false, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OrderEngine.TotalKopecks(100_00, true, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OrderEngine.TotalKopecks(null, false, -1));
    }
}
