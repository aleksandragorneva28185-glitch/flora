using Flora.App.Presentation;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Панель сроков главного окна: дни до завядания, статусы «скоро завянет»,
/// «уценка N%», «завял», цена со скидкой от цены продажи цветка, сводка
/// и счётчики, пороги из настроек и текущая дата из IClock.
/// </summary>
public class MainViewModelShelfTests
{
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };
    private readonly FakeDialogService _dialogs = new();

    private MainViewModel Create() =>
        new(_bouquets, _batches, _flowers, _settings, _clock, _dialogs);

    private void SeedRose()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
    }

    private void SeedBatch(long id, DateOnly expiresOn, long flowerId = 1, int remaining = 10)
    {
        _batches.Batches.Add(new FlowerBatch
        {
            Id = id,
            FlowerId = flowerId,
            SupplierId = 1,
            Quantity = 10,
            Remaining = remaining,
            ArrivedOn = expiresOn.AddDays(-6),
            ExpiresOn = expiresOn,
            PurchasePriceKopecks = 70_00,
        });
    }

    [Fact]
    public void BatchStatuses_AllFourBranches_WithDaysStatusAndPrice()
    {
        SeedRose();
        SeedBatch(1, new DateOnly(2026, 12, 25)); // дней 8 → свежий
        SeedBatch(2, new DateOnly(2026, 12, 20)); // дней 3 → скоро завянет
        SeedBatch(3, new DateOnly(2026, 12, 19)); // дней 2 → уценка 20 %
        SeedBatch(4, new DateOnly(2026, 12, 17)); // дней 0 → завял

        MainViewModel viewModel = Create();

        BatchRowViewModel fresh = viewModel.Batches.Single(b => b.ExpiresOn == new DateOnly(2026, 12, 25));
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal(ShelfStatus.Fresh, fresh.Status);
        Assert.Equal("свежий", fresh.StatusText);
        Assert.Equal("150,00 ₽", fresh.PriceText);

        BatchRowViewModel soon = viewModel.Batches.Single(b => b.ExpiresOn == new DateOnly(2026, 12, 20));
        Assert.Equal(3, soon.DaysLeft);
        Assert.Equal(ShelfStatus.ExpiringSoon, soon.Status);
        Assert.Equal("скоро завянет", soon.StatusText);
        Assert.Equal("150,00 ₽", soon.PriceText);

        BatchRowViewModel discounted = viewModel.Batches.Single(b => b.ExpiresOn == new DateOnly(2026, 12, 19));
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, discounted.Status);
        Assert.Equal(20, discounted.DiscountPercent);
        Assert.Equal("уценка 20%", discounted.StatusText);
        Assert.Equal("120,00 ₽", discounted.PriceText);

        BatchRowViewModel expired = viewModel.Batches.Single(b => b.ExpiresOn == new DateOnly(2026, 12, 17));
        Assert.Equal(0, expired.DaysLeft);
        Assert.Equal(ShelfStatus.Expired, expired.Status);
        Assert.Equal("завял", expired.StatusText);
        Assert.Equal("—", expired.PriceText);
    }

    [Fact]
    public void ExpiredLongAgo_DaysLeftIsNegative_AndStatusIsExpired()
    {
        SeedRose();
        SeedBatch(1, new DateOnly(2026, 12, 15)); // дней −2

        MainViewModel viewModel = Create();

        BatchRowViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal(-2, row.DaysLeft);
        Assert.Equal(ShelfStatus.Expired, row.Status);
        Assert.Equal("завял", row.StatusText);
    }

    [Fact]
    public void SummaryAndCounters_CountStatuses()
    {
        SeedRose();
        SeedBatch(1, new DateOnly(2026, 12, 25)); // свежий
        SeedBatch(2, new DateOnly(2026, 12, 20)); // скоро завянет
        SeedBatch(3, new DateOnly(2026, 12, 19)); // уценка
        SeedBatch(4, new DateOnly(2026, 12, 17)); // завял
        SeedBatch(5, new DateOnly(2026, 12, 16)); // завял

        MainViewModel viewModel = Create();

        Assert.Equal(1, viewModel.ExpiringSoonCount);
        Assert.Equal(1, viewModel.DiscountedCount);
        Assert.Equal(2, viewModel.ExpiredCount);
        Assert.Equal("Скоро завянут: 1, уценены: 1, завяли: 2", viewModel.ShelfSummary);
    }

    [Fact]
    public void NoBatches_SummaryIsEmpty_CountersZero()
    {
        SeedRose();

        MainViewModel viewModel = Create();

        Assert.Empty(viewModel.Batches);
        Assert.Equal(string.Empty, viewModel.ShelfSummary);
        Assert.Equal(0, viewModel.ExpiringSoonCount);
        Assert.Equal(0, viewModel.DiscountedCount);
        Assert.Equal(0, viewModel.ExpiredCount);
    }

    [Fact]
    public void Settings_ChangeThresholdsAndPercent()
    {
        SeedRose();
        _settings.Set(SettingsKeys.WarningDays, "5");
        _settings.Set(SettingsKeys.DiscountDays, "4");
        _settings.Set(SettingsKeys.DiscountPercent, "10");
        SeedBatch(1, new DateOnly(2026, 12, 22)); // дней 5 → скоро завянет (порог 5)
        SeedBatch(2, new DateOnly(2026, 12, 21)); // дней 4 → уценка 10 %

        MainViewModel viewModel = Create();

        BatchRowViewModel soon = viewModel.Batches.Single(b => b.ExpiresOn == new DateOnly(2026, 12, 22));
        Assert.Equal(ShelfStatus.ExpiringSoon, soon.Status);
        Assert.Equal("скоро завянет", soon.StatusText);

        BatchRowViewModel discounted = viewModel.Batches.Single(b => b.ExpiresOn == new DateOnly(2026, 12, 21));
        Assert.Equal(ShelfStatus.Discounted, discounted.Status);
        Assert.Equal(10, discounted.DiscountPercent);
        Assert.Equal("уценка 10%", discounted.StatusText);
        Assert.Equal("135,00 ₽", discounted.PriceText);
    }

    [Fact]
    public void ClockMoves_ReloadChangesStatusAndPrice()
    {
        SeedRose();
        SeedBatch(1, new DateOnly(2026, 12, 19)); // при 17.12 дней 3 → скоро завянет
        _clock.Now = new DateTime(2026, 12, 17, 9, 0, 0);
        MainViewModel viewModel = Create();

        BatchRowViewModel before = Assert.Single(viewModel.Batches);
        Assert.Equal(3, before.DaysLeft);
        Assert.Equal("скоро завянет", before.StatusText);
        Assert.Equal("150,00 ₽", before.PriceText);

        _clock.Now = new DateTime(2026, 12, 18, 9, 0, 0);
        viewModel.Reload();

        BatchRowViewModel after = Assert.Single(viewModel.Batches);
        Assert.Equal(2, after.DaysLeft);
        Assert.Equal("уценка 20%", after.StatusText);
        Assert.Equal("120,00 ₽", after.PriceText);
        Assert.Equal(1, viewModel.DiscountedCount);
    }

    [Fact]
    public void UnknownFlower_ShowsDashNameAndPrice_StatusStillByExpiry()
    {
        SeedBatch(1, new DateOnly(2026, 12, 18), flowerId: 99); // дней 1

        MainViewModel viewModel = Create();

        BatchRowViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("—", row.FlowerName);
        Assert.Equal("—", row.PriceText);
        Assert.Equal(1, row.DaysLeft);
        Assert.Equal("уценка 20%", row.StatusText);
    }

    [Fact]
    public void DiscountUsesFlowerSellingPrice_NotPurchasePrice()
    {
        SeedRose(); // цена продажи 150,00, закупка партии 70,00
        SeedBatch(1, new DateOnly(2026, 12, 18)); // последний день → уценка

        MainViewModel viewModel = Create();

        Assert.Equal("120,00 ₽", Assert.Single(viewModel.Batches).PriceText);
    }

    [Fact]
    public void ZeroRemainingBatch_IsNotShown_EvenIfDiscounted()
    {
        SeedRose();
        SeedBatch(1, new DateOnly(2026, 12, 18), remaining: 0);

        MainViewModel viewModel = Create();

        Assert.Empty(viewModel.Batches);
        Assert.Equal(0, viewModel.DiscountedCount);
    }
}
