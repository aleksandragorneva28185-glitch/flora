using Flora.App.Presentation;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт UI-оболочки сроков: подписи ShelfStatusText и строки
/// BatchRowViewModel (дни, статус, скидка, цена, прочерки у завядших
/// и при неизвестном цветке, null-аргументы).
/// </summary>
public class ShelfUiContractTests
{
    private static readonly DateOnly Expires = new(2026, 12, 10);

    private static FlowerBatch Batch(int remaining = 5, DateOnly? expires = null) => new()
    {
        Id = 1,
        FlowerId = 1,
        SupplierId = 1,
        Quantity = 10,
        Remaining = remaining,
        ArrivedOn = (expires ?? Expires).AddDays(-6),
        ExpiresOn = expires ?? Expires,
        PurchasePriceKopecks = 70_00,
    };

    [Theory]
    [InlineData(ShelfStatus.Fresh, 0, "свежий")]
    [InlineData(ShelfStatus.ExpiringSoon, 0, "скоро завянет")]
    [InlineData(ShelfStatus.Discounted, 20, "уценка 20%")]
    [InlineData(ShelfStatus.Discounted, 5, "уценка 5%")]
    [InlineData(ShelfStatus.Expired, 0, "завял")]
    public void ShelfStatusText_For_AllStatuses_ReturnsExpectedLabel(
        ShelfStatus status, int discountPercent, string expected)
    {
        var state = new BatchShelfState(2, status, discountPercent, 150_00, 150_00);

        Assert.Equal(expected, ShelfStatusText.For(state));
    }

    [Fact]
    public void ShelfStatusText_ForNull_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ShelfStatusText.For(null!));
    }

    [Theory]
    [InlineData(2026, 12, 5, 6, ShelfStatus.Fresh, 0, "свежий", 150_00)]
    [InlineData(2026, 12, 8, 3, ShelfStatus.ExpiringSoon, 0, "скоро завянет", 150_00)]
    [InlineData(2026, 12, 9, 2, ShelfStatus.Discounted, 20, "уценка 20%", 120_00)]
    [InlineData(2026, 12, 10, 1, ShelfStatus.Discounted, 20, "уценка 20%", 120_00)]
    [InlineData(2026, 12, 11, 0, ShelfStatus.Expired, 0, "завял", -1)]
    [InlineData(2026, 12, 15, -4, ShelfStatus.Expired, 0, "завял", -1)]
    public void BatchRowViewModel_StatusBranches_FormatDaysStatusAndPrice(
        int year, int month, int day,
        int expectedDays, ShelfStatus expectedStatus,
        int expectedDiscountPercent, string expectedStatusText, long expectedPriceKopecks)
    {
        BatchRowViewModel row = new(
            Batch(),
            "Роза",
            150_00,
            new DateOnly(year, month, day),
            ShelfPolicy.Default);

        Assert.Equal("Роза", row.FlowerName);
        Assert.Equal(5, row.Remaining);
        Assert.Equal(Expires, row.ExpiresOn);
        Assert.Equal("10.12.2026", row.ExpiresText);
        Assert.Equal(expectedDays, row.DaysLeft);
        Assert.Equal(expectedStatus, row.Status);
        Assert.Equal(expectedDiscountPercent, row.DiscountPercent);
        Assert.Equal(expectedStatusText, row.StatusText);
        Assert.Equal(
            expectedPriceKopecks < 0
                ? "—"
                : MoneyText.Format(expectedPriceKopecks),
            row.PriceText);
    }

    [Fact]
    public void BatchRowViewModel_NullPrice_ShowsDashPrice_ButStatusAndDaysComputed()
    {
        BatchRowViewModel row = new(
            Batch(), "—", null, new DateOnly(2026, 12, 9), ShelfPolicy.Default);

        Assert.Equal("—", row.FlowerName);
        Assert.Equal("—", row.PriceText);
        Assert.Equal(2, row.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, row.Status);
        Assert.Equal(20, row.DiscountPercent);
        Assert.Equal("уценка 20%", row.StatusText);
    }

    [Fact]
    public void BatchRowViewModel_NullBatchOrPolicy_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            () => new BatchRowViewModel(
                null!, "Роза", 150_00, new DateOnly(2026, 12, 9), ShelfPolicy.Default));
        Assert.Throws<ArgumentNullException>(
            () => new BatchRowViewModel(
                Batch(), "Роза", 150_00, new DateOnly(2026, 12, 9), null!));
    }

    [Fact]
    public void BatchRowViewModel_ZeroDiscountPercent_ShowsExpiringSoonWithOriginalPrice()
    {
        var policy = new ShelfPolicy(3, 2, 0);

        BatchRowViewModel row = new(
            Batch(), "Роза", 150_00, new DateOnly(2026, 12, 9), policy);

        Assert.Equal(2, row.DaysLeft);
        Assert.Equal(ShelfStatus.ExpiringSoon, row.Status);
        Assert.Equal(0, row.DiscountPercent);
        Assert.Equal("скоро завянет", row.StatusText);
        Assert.Equal("150,00 ₽", row.PriceText);
    }

    [Fact]
    public void BatchRowViewModel_CustomPercent_ShowsDiscountLabelAndRoundedPrice()
    {
        var policy = new ShelfPolicy(3, 2, 15);

        BatchRowViewModel row = new(
            Batch(), "Роза", 150_00, new DateOnly(2026, 12, 9), policy);

        Assert.Equal(ShelfStatus.Discounted, row.Status);
        Assert.Equal(15, row.DiscountPercent);
        Assert.Equal("уценка 15%", row.StatusText);
        Assert.Equal("127,50 ₽", row.PriceText);
    }

    [Fact]
    public void BatchRowViewModel_DiscountedLargePrice_UsesNonBreakingSpace()
    {
        BatchRowViewModel row = new(
            Batch(), "Роза", 2_500_00, new DateOnly(2026, 12, 9), ShelfPolicy.Default);

        Assert.Equal("уценка 20%", row.StatusText);
        Assert.Equal("2\u00A0000,00 ₽", row.PriceText);
    }
}
