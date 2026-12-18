using Flora.App.Presentation;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт моделей представления шага 5: панель сроков главного окна
/// и окно поступлений — все статусы, дни, цены от справочника цветов,
/// настройки, смена даты IClock, неизвестный цветок и нулевой остаток.
/// </summary>
public class DiscountViewModelContractTests
{
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeSupplierRepository _suppliers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };
    private readonly FakeDialogService _dialogs = new();

    private MainViewModel CreateMain() =>
        new(_bouquets, _batches, _flowers, _settings, _clock, _dialogs);

    private BatchesViewModel CreateBatches() =>
        new(_batches, _flowers, _suppliers, _settings, _clock);

    private void SeedRose()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
    }

    private void SeedSupplier()
    {
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
    }

    private void SeedBatch(
        long id, DateOnly expiresOn, long flowerId = 1,
        int quantity = 10, int remaining = 10, long purchasePriceKopecks = 70_00)
    {
        _batches.Batches.Add(new FlowerBatch
        {
            Id = id,
            FlowerId = flowerId,
            SupplierId = 1,
            Quantity = quantity,
            Remaining = remaining,
            ArrivedOn = expiresOn.AddDays(-6),
            ExpiresOn = expiresOn,
            PurchasePriceKopecks = purchasePriceKopecks,
        });
    }

    [Fact]
    public void MainViewModel_AllFourStatuses_ShowsDaysLabelsPricesAndSummary()
    {
        SeedRose();
        SeedBatch(1, new DateOnly(2026, 12, 25)); // дней 8 → свежий
        SeedBatch(2, new DateOnly(2026, 12, 20)); // дней 3 → скоро завянет
        SeedBatch(3, new DateOnly(2026, 12, 19)); // дней 2 → уценка 20 %
        SeedBatch(4, new DateOnly(2026, 12, 17)); // дней 0 → завял

        MainViewModel viewModel = CreateMain();

        BatchRowViewModel fresh = viewModel.Batches.Single(
            b => b.ExpiresOn == new DateOnly(2026, 12, 25));
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal(ShelfStatus.Fresh, fresh.Status);
        Assert.Equal("свежий", fresh.StatusText);
        Assert.Equal("150,00 ₽", fresh.PriceText);

        BatchRowViewModel soon = viewModel.Batches.Single(
            b => b.ExpiresOn == new DateOnly(2026, 12, 20));
        Assert.Equal(3, soon.DaysLeft);
        Assert.Equal(ShelfStatus.ExpiringSoon, soon.Status);
        Assert.Equal("скоро завянет", soon.StatusText);
        Assert.Equal("150,00 ₽", soon.PriceText);

        BatchRowViewModel discounted = viewModel.Batches.Single(
            b => b.ExpiresOn == new DateOnly(2026, 12, 19));
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, discounted.Status);
        Assert.Equal(20, discounted.DiscountPercent);
        Assert.Equal("уценка 20%", discounted.StatusText);
        Assert.Equal("120,00 ₽", discounted.PriceText);

        BatchRowViewModel expired = viewModel.Batches.Single(
            b => b.ExpiresOn == new DateOnly(2026, 12, 17));
        Assert.Equal(0, expired.DaysLeft);
        Assert.Equal(ShelfStatus.Expired, expired.Status);
        Assert.Equal("завял", expired.StatusText);
        Assert.Equal("—", expired.PriceText);

        Assert.Equal(1, viewModel.ExpiringSoonCount);
        Assert.Equal(1, viewModel.DiscountedCount);
        Assert.Equal(1, viewModel.ExpiredCount);
        Assert.Equal(
            "Скоро завянут: 1, уценены: 1, завяли: 1",
            viewModel.ShelfSummary);
        Assert.Equal("Букетов: 0, партий с остатком: 4", viewModel.StatusText);
    }

    [Fact]
    public void MainViewModel_NoBatches_ShelfSummaryEmptyAndCountersZero()
    {
        SeedRose();

        MainViewModel viewModel = CreateMain();

        Assert.Empty(viewModel.Batches);
        Assert.Equal(string.Empty, viewModel.ShelfSummary);
        Assert.Equal(0, viewModel.ExpiringSoonCount);
        Assert.Equal(0, viewModel.DiscountedCount);
        Assert.Equal(0, viewModel.ExpiredCount);
        Assert.Equal("Букетов: 0, партий с остатком: 0", viewModel.StatusText);
    }

    [Fact]
    public void MainViewModel_SettingsChangeThresholdsAndPercent_AffectsStatusAndPrice()
    {
        SeedRose();
        _settings.Set(SettingsKeys.WarningDays, "5");
        _settings.Set(SettingsKeys.DiscountDays, "4");
        _settings.Set(SettingsKeys.DiscountPercent, "10");
        SeedBatch(1, new DateOnly(2026, 12, 22)); // дней 5 → порог предупреждения
        SeedBatch(2, new DateOnly(2026, 12, 21)); // дней 4 → уценка 10 %

        MainViewModel viewModel = CreateMain();

        BatchRowViewModel soon = viewModel.Batches.Single(
            b => b.ExpiresOn == new DateOnly(2026, 12, 22));
        Assert.Equal(5, soon.DaysLeft);
        Assert.Equal(ShelfStatus.ExpiringSoon, soon.Status);
        Assert.Equal("скоро завянет", soon.StatusText);
        Assert.Equal("150,00 ₽", soon.PriceText);

        BatchRowViewModel discounted = viewModel.Batches.Single(
            b => b.ExpiresOn == new DateOnly(2026, 12, 21));
        Assert.Equal(4, discounted.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, discounted.Status);
        Assert.Equal(10, discounted.DiscountPercent);
        Assert.Equal("уценка 10%", discounted.StatusText);
        Assert.Equal("135,00 ₽", discounted.PriceText);

        Assert.Equal(1, viewModel.ExpiringSoonCount);
        Assert.Equal(1, viewModel.DiscountedCount);
        Assert.Equal(0, viewModel.ExpiredCount);
    }

    [Fact]
    public void MainViewModel_ClockChanges_ReloadRecalculatesStatusesAndPrices()
    {
        SeedRose();
        SeedBatch(1, new DateOnly(2026, 12, 19));
        _clock.Now = new DateTime(2026, 12, 17, 9, 0, 0);
        MainViewModel viewModel = CreateMain();

        BatchRowViewModel before = Assert.Single(viewModel.Batches);
        Assert.Equal(3, before.DaysLeft);
        Assert.Equal("скоро завянет", before.StatusText);
        Assert.Equal("150,00 ₽", before.PriceText);

        _clock.Now = new DateTime(2026, 12, 18, 9, 0, 0);
        viewModel.Reload();

        BatchRowViewModel discounted = Assert.Single(viewModel.Batches);
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal("уценка 20%", discounted.StatusText);
        Assert.Equal("120,00 ₽", discounted.PriceText);
        Assert.Equal(1, viewModel.DiscountedCount);
        Assert.Equal(0, viewModel.ExpiredCount);

        _clock.Now = new DateTime(2026, 12, 20, 9, 0, 0);
        viewModel.Reload();

        BatchRowViewModel expired = Assert.Single(viewModel.Batches);
        Assert.Equal(0, expired.DaysLeft);
        Assert.Equal("завял", expired.StatusText);
        Assert.Equal("—", expired.PriceText);
        Assert.Equal(0, viewModel.DiscountedCount);
        Assert.Equal(1, viewModel.ExpiredCount);
        Assert.Equal(
            "Скоро завянут: 0, уценены: 0, завяли: 1",
            viewModel.ShelfSummary);
    }

    [Fact]
    public void MainViewModel_PriceUsesFlowerSellingPrice_NotPurchasePrice()
    {
        SeedRose(); // цена продажи 150,00, закупка партии 70,00
        SeedBatch(
            1,
            new DateOnly(2026, 12, 18), // последний день → уценка 20 %
            purchasePriceKopecks: 70_00);

        MainViewModel viewModel = CreateMain();

        BatchRowViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("120,00 ₽", row.PriceText);
        Assert.NotEqual("56,00 ₽", row.PriceText);
    }

    [Fact]
    public void MainViewModel_UnknownFlower_ShowsDashNameAndPrice_StatusByExpiry()
    {
        SeedBatch(1, new DateOnly(2026, 12, 18), flowerId: 99); // дней 1

        MainViewModel viewModel = CreateMain();

        BatchRowViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("—", row.FlowerName);
        Assert.Equal("—", row.PriceText);
        Assert.Equal(1, row.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, row.Status);
        Assert.Equal("уценка 20%", row.StatusText);
        Assert.Equal(1, viewModel.DiscountedCount);
    }

    [Fact]
    public void MainViewModel_DiscountDaysGreaterThanWarningDays_UsesDiscountPriority()
    {
        SeedRose();
        _settings.Set(SettingsKeys.WarningDays, "2");
        _settings.Set(SettingsKeys.DiscountDays, "5");
        _settings.Set(SettingsKeys.DiscountPercent, "15");
        SeedBatch(1, new DateOnly(2026, 12, 22)); // дней 5

        MainViewModel viewModel = CreateMain();

        BatchRowViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal(5, row.DaysLeft);
        Assert.Equal(ShelfStatus.Discounted, row.Status);
        Assert.Equal(15, row.DiscountPercent);
        Assert.Equal("уценка 15%", row.StatusText);
        Assert.Equal("127,50 ₽", row.PriceText);
        Assert.Equal(0, viewModel.ExpiringSoonCount);
        Assert.Equal(1, viewModel.DiscountedCount);
        Assert.Equal(
            "Скоро завянут: 0, уценены: 1, завяли: 0",
            viewModel.ShelfSummary);
    }

    [Fact]
    public void MainViewModel_DiscountPercentZero_DisablesDiscountInSettings()
    {
        SeedRose();
        _settings.Set(SettingsKeys.DiscountPercent, "0");
        SeedBatch(1, new DateOnly(2026, 12, 19)); // дней 2

        MainViewModel viewModel = CreateMain();

        BatchRowViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal(2, row.DaysLeft);
        Assert.Equal(ShelfStatus.ExpiringSoon, row.Status);
        Assert.Equal("скоро завянет", row.StatusText);
        Assert.Equal("150,00 ₽", row.PriceText);
        Assert.Equal(1, viewModel.ExpiringSoonCount);
        Assert.Equal(0, viewModel.DiscountedCount);
    }

    [Fact]
    public void MainViewModel_ZeroRemainingHidden_ButBatchesWindowShowsRow()
    {
        SeedRose();
        SeedSupplier();
        SeedBatch(
            1,
            new DateOnly(2026, 12, 18), // дней 1
            quantity: 10,
            remaining: 0);

        MainViewModel main = CreateMain();
        BatchesViewModel batches = CreateBatches();

        Assert.Empty(main.Batches);
        Assert.Equal(0, main.DiscountedCount);
        Assert.Equal(string.Empty, main.ShelfSummary);
        Assert.Equal("Букетов: 0, партий с остатком: 0", main.StatusText);

        BatchesViewModel.BatchItemViewModel row =
            Assert.Single(batches.Batches);
        Assert.Equal(0, row.Remaining);
        Assert.Equal("0 (закончилась)", row.RemainingText);
        Assert.Equal(1, row.DaysLeft);
        Assert.Equal("уценка 20%", row.StatusText);
        Assert.Equal("120,00 ₽", row.PriceText);
    }

    [Fact]
    public void BatchesViewModel_AllFourStatuses_ShowsDaysLabelsPricesAndFlowerPrice()
    {
        SeedRose();
        SeedSupplier();
        SeedBatch(1, new DateOnly(2026, 12, 25)); // дней 8 → свежий
        SeedBatch(2, new DateOnly(2026, 12, 20)); // дней 3 → скоро завянет
        SeedBatch(3, new DateOnly(2026, 12, 19)); // дней 2 → уценка 20 %
        SeedBatch(4, new DateOnly(2026, 12, 17)); // дней 0 → завял

        BatchesViewModel viewModel = CreateBatches();

        BatchesViewModel.FlowerOption option = Assert.Single(viewModel.FlowerOptions);
        Assert.Equal(150_00, option.PriceKopecks);

        BatchesViewModel.BatchItemViewModel fresh =
            viewModel.Batches.Single(b => b.Id == 1);
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal("свежий", fresh.StatusText);
        Assert.Equal("150,00 ₽", fresh.PriceText);

        BatchesViewModel.BatchItemViewModel soon =
            viewModel.Batches.Single(b => b.Id == 2);
        Assert.Equal(3, soon.DaysLeft);
        Assert.Equal("скоро завянет", soon.StatusText);
        Assert.Equal("150,00 ₽", soon.PriceText);

        BatchesViewModel.BatchItemViewModel discounted =
            viewModel.Batches.Single(b => b.Id == 3);
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal("уценка 20%", discounted.StatusText);
        Assert.Equal("120,00 ₽", discounted.PriceText);

        BatchesViewModel.BatchItemViewModel expired =
            viewModel.Batches.Single(b => b.Id == 4);
        Assert.Equal(0, expired.DaysLeft);
        Assert.Equal("завял", expired.StatusText);
        Assert.Equal("—", expired.PriceText);
    }

    [Fact]
    public void BatchesViewModel_SettingsAndClockChange_ReloadRecalculates()
    {
        SeedRose();
        SeedSupplier();
        _settings.Set(SettingsKeys.DiscountPercent, "10");
        SeedBatch(1, new DateOnly(2026, 12, 19));
        _clock.Now = new DateTime(2026, 12, 17, 9, 0, 0);
        BatchesViewModel viewModel = CreateBatches();

        BatchesViewModel.BatchItemViewModel before = Assert.Single(viewModel.Batches);
        Assert.Equal(3, before.DaysLeft);
        Assert.Equal("скоро завянет", before.StatusText);
        Assert.Equal("150,00 ₽", before.PriceText);

        _settings.Set(SettingsKeys.DiscountPercent, "15");
        _clock.Now = new DateTime(2026, 12, 18, 9, 0, 0);
        viewModel.Reload();

        BatchesViewModel.BatchItemViewModel after = Assert.Single(viewModel.Batches);
        Assert.Equal(2, after.DaysLeft);
        Assert.Equal("уценка 15%", after.StatusText);
        Assert.Equal("127,50 ₽", after.PriceText);
    }

    [Fact]
    public void BatchesViewModel_UnknownFlower_ShowsDashNameAndPrice_StatusByExpiry()
    {
        SeedRose();
        SeedSupplier();
        SeedBatch(1, new DateOnly(2026, 12, 17), flowerId: 99); // дней 0

        BatchesViewModel viewModel = CreateBatches();

        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("—", row.FlowerName);
        Assert.Equal("—", row.PriceText);
        Assert.Equal(0, row.DaysLeft);
        Assert.Equal("завял", row.StatusText);
    }
}
