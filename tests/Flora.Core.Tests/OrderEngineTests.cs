using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.Core.Tests;

/// <summary>
/// Логика заказов: цепочка статусов (разрешённые и запрещённые переходы),
/// просрочка срока готовности, сумма заказа с доставкой.
/// </summary>
public class OrderEngineTests
{
    [Theory]
    [InlineData(OrderStatus.New, OrderStatus.InProgress)]
    [InlineData(OrderStatus.New, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.InProgress, OrderStatus.Ready)]
    [InlineData(OrderStatus.InProgress, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Ready, OrderStatus.Delivered)]
    [InlineData(OrderStatus.Ready, OrderStatus.Cancelled)]
    public void CanTransition_Allowed_ReturnsTrue(OrderStatus from, OrderStatus to)
    {
        Assert.True(OrderEngine.CanTransition(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.New, OrderStatus.New)]
    [InlineData(OrderStatus.New, OrderStatus.Ready)]
    [InlineData(OrderStatus.New, OrderStatus.Delivered)]
    [InlineData(OrderStatus.InProgress, OrderStatus.New)]
    [InlineData(OrderStatus.InProgress, OrderStatus.InProgress)]
    [InlineData(OrderStatus.InProgress, OrderStatus.Delivered)]
    [InlineData(OrderStatus.Ready, OrderStatus.New)]
    [InlineData(OrderStatus.Ready, OrderStatus.InProgress)]
    [InlineData(OrderStatus.Ready, OrderStatus.Ready)]
    [InlineData(OrderStatus.Delivered, OrderStatus.New)]
    [InlineData(OrderStatus.Delivered, OrderStatus.InProgress)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Ready)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Delivered, OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.New)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.InProgress)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Ready)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Cancelled)]
    public void CanTransition_Forbidden_ReturnsFalse(OrderStatus from, OrderStatus to)
    {
        Assert.False(OrderEngine.CanTransition(from, to));
    }

    [Fact]
    public void IsOverdue_ActiveOrdersWithPastDueDate_AreOverdue()
    {
        DateOnly today = new(2026, 12, 18);
        DateOnly yesterday = new(2026, 12, 17);

        Assert.True(OrderEngine.IsOverdue(OrderStatus.New, yesterday, today));
        Assert.True(OrderEngine.IsOverdue(OrderStatus.InProgress, yesterday, today));
        Assert.True(OrderEngine.IsOverdue(OrderStatus.New, new DateOnly(2026, 12, 1), today));
    }

    [Fact]
    public void IsOverdue_DueTodayOrFuture_IsNotOverdue()
    {
        DateOnly today = new(2026, 12, 18);

        Assert.False(OrderEngine.IsOverdue(OrderStatus.New, today, today));
        Assert.False(OrderEngine.IsOverdue(OrderStatus.InProgress, today, today));
        Assert.False(OrderEngine.IsOverdue(OrderStatus.New, new DateOnly(2026, 12, 20), today));
    }

    [Theory]
    [InlineData(OrderStatus.Ready)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void IsOverdue_FinishedOrders_AreNeverOverdue(OrderStatus status)
    {
        DateOnly today = new(2026, 12, 18);

        Assert.False(OrderEngine.IsOverdue(status, new DateOnly(2026, 12, 1), today));
    }

    [Fact]
    public void TotalKopecks_WithoutDelivery_IsBouquetPrice()
    {
        Assert.Equal(2_500_00, OrderEngine.TotalKopecks(2_500_00, deliveryNeeded: false, 350_00));
    }

    [Fact]
    public void TotalKopecks_WithDelivery_AddsDeliveryCost()
    {
        Assert.Equal(2_850_00, OrderEngine.TotalKopecks(2_500_00, deliveryNeeded: true, 350_00));
        Assert.Equal(2_500_00, OrderEngine.TotalKopecks(2_500_00, deliveryNeeded: true, 0));
    }

    [Fact]
    public void TotalKopecks_UnknownBouquetPrice_ReturnsNull()
    {
        Assert.Null(OrderEngine.TotalKopecks(null, deliveryNeeded: false, 0));
        Assert.Null(OrderEngine.TotalKopecks(null, deliveryNeeded: true, 350_00));
    }

    [Fact]
    public void TotalKopecks_NegativeArguments_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OrderEngine.TotalKopecks(-1, false, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OrderEngine.TotalKopecks(100_00, true, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => OrderEngine.TotalKopecks(null, false, -1));
    }
}
