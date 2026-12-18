using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Окно поступлений: оприходование партии, срок годности от даты
/// поступления, ручное списание с причиной и историей.
/// </summary>
public class BatchesViewModelTests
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
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        _flowers.Flowers.Add(new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 120_00, ShelfLifeDays = 5 });
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        _suppliers.Suppliers.Add(new Supplier { Id = 2, Name = "Цветторг" });
    }

    private FlowerBatch SeedBatch(long id = 1, int quantity = 20, int remaining = 20, long flowerId = 1)
    {
        var batch = new FlowerBatch
        {
            Id = id,
            FlowerId = flowerId,
            SupplierId = 1,
            Quantity = quantity,
            Remaining = remaining,
            ArrivedOn = new DateOnly(2026, 12, 15),
            ExpiresOn = new DateOnly(2026, 12, 21),
            PurchasePriceKopecks = 70_00,
            Note = "партия утренняя",
        };
        _batches.Batches.Add(batch);
        return batch;
    }

    [Fact]
    public void Constructor_LoadsBatchesWithNames_AndDefaultArrivalDateFromClock()
    {
        SeedReferences();
        SeedBatch();

        BatchesViewModel viewModel = Create();

        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("Роза", row.FlowerName);
        Assert.Equal("Теплица № 1", row.SupplierName);
        Assert.Equal("15.12.2026", row.ArrivedText);
        Assert.Equal("21.12.2026", row.ExpiresText);
        Assert.Equal("70,00 ₽", row.PurchasePriceText);
        Assert.Equal("партия утренняя", row.NoteText);
        Assert.Equal("18.12.2026", viewModel.NewArrivedOnText);
        Assert.Equal(2, viewModel.FlowerOptions.Count);
        Assert.Empty(viewModel.WriteOffs);
    }

    [Fact]
    public void Add_ValidBatch_ComputesExpiresOnFromArrivalAndShelfLife()
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewFlower = viewModel.FlowerOptions.Single(o => o.Name == "Роза");
        viewModel.NewSupplier = viewModel.SupplierOptions.Single(o => o.Name == "Цветторг");
        viewModel.NewQuantityText = "20";
        viewModel.NewArrivedOnText = "01.12.2026";
        viewModel.NewPurchasePriceText = "70,00";
        viewModel.NewNote = "  утренний привоз  ";

        viewModel.AddCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        FlowerBatch saved = Assert.Single(_batches.Batches);
        Assert.Equal(20, saved.Quantity);
        Assert.Equal(20, saved.Remaining);
        Assert.Equal(new DateOnly(2026, 12, 1), saved.ArrivedOn);
        Assert.Equal(new DateOnly(2026, 12, 7), saved.ExpiresOn);
        Assert.Equal(70_00, saved.PurchasePriceKopecks);
        Assert.Equal("утренний привоз", saved.Note);
        Assert.Equal("01.12.2026", saved.ArrivedOn.ToString("dd.MM.yyyy"));
        Assert.Equal(string.Empty, viewModel.NewQuantityText);
        Assert.Equal(string.Empty, viewModel.NewPurchasePriceText);
        Assert.Equal(string.Empty, viewModel.NewNote);
        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("Роза", row.FlowerName);
        Assert.Equal("Цветторг", row.SupplierName);
        Assert.Equal("07.12.2026", row.ExpiresText);
    }

    [Fact]
    public void Add_WithoutFlowerOrSupplier_ShowsValidation()
    {
        BatchesViewModel viewModel = Create();
        Assert.Null(viewModel.NewFlower);
        Assert.Null(viewModel.NewSupplier);

        viewModel.AddCommand.Execute(null);
        Assert.Equal("Выберите цветок.", viewModel.ValidationSummary);

        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", ShelfLifeDays = 7 });
        viewModel.Reload();
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Выберите поставщика.", viewModel.ValidationSummary);
        Assert.Empty(_batches.Batches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("abc")]
    [InlineData("2,5")]
    public void Add_InvalidQuantity_ShowsValidation(string quantity)
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewQuantityText = quantity;
        viewModel.NewPurchasePriceText = "70,00";

        viewModel.AddCommand.Execute(null);

        Assert.Equal("Количество — целое число больше нуля.", viewModel.ValidationSummary);
        Assert.Empty(_batches.Batches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("31.02.2026")]
    [InlineData("2026-12-01")]
    [InlineData("1.12.26")]
    public void Add_InvalidDate_ShowsValidation(string date)
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewQuantityText = "20";
        viewModel.NewArrivedOnText = date;
        viewModel.NewPurchasePriceText = "70,00";

        viewModel.AddCommand.Execute(null);

        Assert.Equal("Дата поступления — дд.мм.гггг, например 05.12.2026.", viewModel.ValidationSummary);
        Assert.Empty(_batches.Batches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("семьдесят")]
    [InlineData("-5")]
    public void Add_InvalidPrice_ShowsValidation(string price)
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewQuantityText = "20";
        viewModel.NewPurchasePriceText = price;

        viewModel.AddCommand.Execute(null);

        Assert.Equal("Закупочная цена — число рублей, например 70,00.", viewModel.ValidationSummary);
        Assert.Empty(_batches.Batches);
    }

    [Fact]
    public void NewExpiresHint_UpdatesOnFlowerAndDateChange()
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewFlower = viewModel.FlowerOptions.Single(o => o.Name == "Хризантема");
        viewModel.NewArrivedOnText = "01.12.2026";

        Assert.Equal("Годен до: 05.12.2026 (срок хранения — 5 дн.)", viewModel.NewExpiresHint);

        viewModel.NewFlower = viewModel.FlowerOptions.Single(o => o.Name == "Роза");
        Assert.Equal("Годен до: 07.12.2026 (срок хранения — 7 дн.)", viewModel.NewExpiresHint);

        viewModel.NewArrivedOnText = "не дата";
        Assert.Equal(string.Empty, viewModel.NewExpiresHint);
    }

    [Fact]
    public void WriteOffCommand_DisabledWithoutSelectedBatch_EnabledAfterSelection()
    {
        SeedReferences();
        SeedBatch();
        BatchesViewModel viewModel = Create();

        Assert.False(viewModel.WriteOffCommand.CanExecute(null));

        viewModel.SelectedBatch = viewModel.Batches[0];

        Assert.True(viewModel.WriteOffCommand.CanExecute(null));
    }

    [Fact]
    public void WriteOff_ReducesRemaining_AndAddsHistoryRowWithReasonAndClockDate()
    {
        SeedReferences();
        SeedBatch(quantity: 20, remaining: 20);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = viewModel.Batches[0];
        viewModel.WriteOffQuantityText = "3";
        viewModel.WriteOffReasonText = "  бой  ";

        viewModel.WriteOffCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(17, _batches.Batches[0].Remaining);
        Assert.Equal(17, viewModel.Batches[0].Remaining);
        Assert.Equal(string.Empty, viewModel.WriteOffQuantityText);
        Assert.Equal(string.Empty, viewModel.WriteOffReasonText);
        BatchesViewModel.WriteOffItemViewModel row = Assert.Single(viewModel.WriteOffs);
        Assert.Equal("18.12.2026", row.DateText);
        Assert.Equal(3, row.Quantity);
        Assert.Equal("бой", row.Reason);
    }

    [Fact]
    public void WriteOff_AllRemaining_BatchStaysInListWithZero()
    {
        SeedReferences();
        SeedBatch(quantity: 5, remaining: 5);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = viewModel.Batches[0];
        viewModel.WriteOffQuantityText = "5";
        viewModel.WriteOffReasonText = "потеря";

        viewModel.WriteOffCommand.Execute(null);

        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal(0, row.Remaining);
        Assert.Equal(5, row.Quantity);
        Assert.Equal("0 (закончилась)", row.RemainingText);
    }

    [Fact]
    public void WriteOff_MoreThanRemaining_ShowsValidation_AndNothingChanges()
    {
        SeedReferences();
        SeedBatch(quantity: 20, remaining: 4);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = viewModel.Batches[0];
        viewModel.WriteOffQuantityText = "5";
        viewModel.WriteOffReasonText = "бой";

        viewModel.WriteOffCommand.Execute(null);

        Assert.Equal("Нельзя списать больше остатка (остаток 4 шт.).", viewModel.ValidationSummary);
        Assert.Equal(4, _batches.Batches[0].Remaining);
        Assert.Empty(_batches.WriteOffs);
        Assert.Empty(viewModel.WriteOffs);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    public void WriteOff_InvalidQuantity_ShowsValidation(string quantity)
    {
        SeedReferences();
        SeedBatch();
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = viewModel.Batches[0];
        viewModel.WriteOffQuantityText = quantity;
        viewModel.WriteOffReasonText = "бой";

        viewModel.WriteOffCommand.Execute(null);

        Assert.Equal("Количество — целое число больше нуля.", viewModel.ValidationSummary);
        Assert.Equal(20, _batches.Batches[0].Remaining);
        Assert.Empty(_batches.WriteOffs);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void WriteOff_EmptyReason_ShowsValidation(string reason)
    {
        SeedReferences();
        SeedBatch();
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = viewModel.Batches[0];
        viewModel.WriteOffQuantityText = "1";
        viewModel.WriteOffReasonText = reason;

        viewModel.WriteOffCommand.Execute(null);

        Assert.Equal("Укажите причину списания.", viewModel.ValidationSummary);
        Assert.Equal(20, _batches.Batches[0].Remaining);
        Assert.Empty(_batches.WriteOffs);
    }

    [Fact]
    public void History_ShowsOnlySelectedBatch_AndAllWhenNothingSelected()
    {
        SeedReferences();
        SeedBatch(id: 1, quantity: 10, remaining: 10);
        SeedBatch(id: 2, quantity: 10, remaining: 10);
        _batches.WriteOff(1, 1, "бой", new DateOnly(2026, 12, 16));
        _batches.WriteOff(2, 2, "потеря", new DateOnly(2026, 12, 17));

        BatchesViewModel viewModel = Create();
        Assert.Equal(2, viewModel.WriteOffs.Count);
        Assert.Equal("потеря", viewModel.WriteOffs[0].Reason);

        viewModel.SelectedBatch = viewModel.Batches.Single(b => b.Id == 1);
        BatchesViewModel.WriteOffItemViewModel first = Assert.Single(viewModel.WriteOffs);
        Assert.Equal("бой", first.Reason);

        viewModel.SelectedBatch = viewModel.Batches.Single(b => b.Id == 2);
        BatchesViewModel.WriteOffItemViewModel second = Assert.Single(viewModel.WriteOffs);
        Assert.Equal("потеря", second.Reason);

        viewModel.SelectedBatch = null;
        Assert.Equal(2, viewModel.WriteOffs.Count);
    }
}
