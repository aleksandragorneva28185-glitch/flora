using Flora.App.Presentation;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Окно поступлений: дни до завядания, статус и цена со скидкой
/// в строках партий; пороги из настроек; пересчёт после смены даты.
/// </summary>
public class BatchesViewModelShelfTests
{
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeSupplierRepository _suppliers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private BatchesViewModel Create() =>
        new(_batches, _flowers, _suppliers, _settings, _clock);

    private void SeedReferences()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
    }

    private void SeedBatch(long id, DateOnly expiresOn, long flowerId = 1)
    {
        _batches.Batches.Add(new FlowerBatch
        {
            Id = id,
            FlowerId = flowerId,
            SupplierId = 1,
            Quantity = 10,
            Remaining = 10,
            ArrivedOn = expiresOn.AddDays(-6),
            ExpiresOn = expiresOn,
            PurchasePriceKopecks = 70_00,
        });
    }

    [Fact]
    public void Rows_ShowDaysLeftStatusAndFinalPrice()
    {
        SeedReferences();
        SeedBatch(1, new DateOnly(2026, 12, 25)); // дней 8 → свежий
        SeedBatch(2, new DateOnly(2026, 12, 20)); // дней 3 → скоро завянет
        SeedBatch(3, new DateOnly(2026, 12, 19)); // дней 2 → уценка 20 %
        SeedBatch(4, new DateOnly(2026, 12, 17)); // дней 0 → завял

        BatchesViewModel viewModel = Create();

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
    public void FlowerOptions_IncludeSellingPrice()
    {
        SeedReferences();

        BatchesViewModel viewModel = Create();

        BatchesViewModel.FlowerOption option = Assert.Single(viewModel.FlowerOptions);
        Assert.Equal(150_00, option.PriceKopecks);
    }

    [Fact]
    public void Settings_ChangePercent_AndDiscountUsesSellingPrice()
    {
        SeedReferences();
        _settings.Set(SettingsKeys.DiscountPercent, "10");
        SeedBatch(1, new DateOnly(2026, 12, 18)); // дней 1

        BatchesViewModel viewModel = Create();

        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("уценка 10%", row.StatusText);
        Assert.Equal("135,00 ₽", row.PriceText); // 150,00 − 10 %, не от закупки 70,00
    }

    [Fact]
    public void ClockMoves_ReloadRecalculatesStatuses()
    {
        SeedReferences();
        SeedBatch(1, new DateOnly(2026, 12, 19)); // при 17.12 дней 3
        _clock.Now = new DateTime(2026, 12, 17, 9, 0, 0);
        BatchesViewModel viewModel = Create();
        Assert.Equal("скоро завянет", Assert.Single(viewModel.Batches).StatusText);

        _clock.Now = new DateTime(2026, 12, 18, 9, 0, 0);
        viewModel.Reload();

        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal(2, row.DaysLeft);
        Assert.Equal("уценка 20%", row.StatusText);
        Assert.Equal("120,00 ₽", row.PriceText);
    }

    [Fact]
    public void UnknownFlower_ShowsDashPrice_ButStatusByExpiry()
    {
        SeedReferences();
        SeedBatch(1, new DateOnly(2026, 12, 17), flowerId: 99); // дней 0

        BatchesViewModel viewModel = Create();

        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("—", row.FlowerName);
        Assert.Equal("—", row.PriceText);
        Assert.Equal("завял", row.StatusText);
    }
}
