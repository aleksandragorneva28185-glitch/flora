using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт BatchesViewModel шага 4: загрузка партий и опций, срок
/// годности, валидация оприходования, подсказка, ручное списание,
/// история и сохранение выбранной партии при Reload.
/// </summary>
public class BatchesViewModelContractTests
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
        _flowers.Flowers.Add(new Flower
        {
            Id = 2, Name = "Хризантема", PriceKopecks = 120_00, ShelfLifeDays = 5,
        });
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        _suppliers.Suppliers.Add(new Supplier { Id = 2, Name = "Цветторг" });
    }

    private FlowerBatch SeedBatch(
        long id = 1,
        long flowerId = 1,
        long supplierId = 1,
        int quantity = 20,
        int remaining = 20,
        string? note = "партия утренняя")
    {
        var batch = new FlowerBatch
        {
            Id = id,
            FlowerId = flowerId,
            SupplierId = supplierId,
            Quantity = quantity,
            Remaining = remaining,
            ArrivedOn = new DateOnly(2026, 12, 15),
            ExpiresOn = new DateOnly(2026, 12, 21),
            PurchasePriceKopecks = 70_00,
            Note = note,
        };
        _batches.Batches.Add(batch);
        return batch;
    }

    [Fact]
    public void Constructor_LoadsOptionsBatchesWithNamesAndDefaultDateFromClock()
    {
        SeedReferences();
        SeedBatch(id: 1, quantity: 20, remaining: 12);
        SeedBatch(
            id: 2, flowerId: 99, supplierId: 98, quantity: 3, remaining: 3, note: null);

        BatchesViewModel viewModel = Create();

        Assert.Equal(2, viewModel.FlowerOptions.Count);
        BatchesViewModel.FlowerOption roseOption =
            viewModel.FlowerOptions.Single(o => o.Id == 1);
        Assert.Equal("Роза", roseOption.Name);
        Assert.Equal(7, roseOption.ShelfLifeDays);

        Assert.Equal(2, viewModel.SupplierOptions.Count);
        Assert.Equal("Цветторг", viewModel.SupplierOptions.Single(o => o.Id == 2).Name);
        Assert.Equal("18.12.2026", viewModel.NewArrivedOnText);
        Assert.NotNull(viewModel.NewFlower);
        Assert.Equal(1, viewModel.NewFlower!.Id);
        Assert.NotNull(viewModel.NewSupplier);
        Assert.Equal(1, viewModel.NewSupplier!.Id);
        Assert.Equal(
            "Годен до: 24.12.2026 (срок хранения — 7 дн.)",
            viewModel.NewExpiresHint);
        Assert.Empty(viewModel.WriteOffs);

        BatchesViewModel.BatchItemViewModel known =
            viewModel.Batches.Single(b => b.Id == 1);
        Assert.Equal("Роза", known.FlowerName);
        Assert.Equal("Теплица № 1", known.SupplierName);
        Assert.Equal(new DateOnly(2026, 12, 15), known.ArrivedOn);
        Assert.Equal(new DateOnly(2026, 12, 21), known.ExpiresOn);
        Assert.Equal("15.12.2026", known.ArrivedText);
        Assert.Equal("21.12.2026", known.ExpiresText);
        Assert.Equal(20, known.Quantity);
        Assert.Equal(12, known.Remaining);
        Assert.Equal("12", known.RemainingText);
        Assert.Equal("70,00 ₽", known.PurchasePriceText);
        Assert.Equal("партия утренняя", known.NoteText);

        BatchesViewModel.BatchItemViewModel unknown =
            viewModel.Batches.Single(b => b.Id == 2);
        Assert.Equal("—", unknown.FlowerName);
        Assert.Equal("—", unknown.SupplierName);
        Assert.Equal("—", unknown.NoteText);
    }

    [Fact]
    public void NewExpiresHint_UpdatesOnFlowerAndDateChange_AndClearsOnInvalidDate()
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();

        viewModel.NewArrivedOnText = "01.12.2026";
        Assert.Equal(
            "Годен до: 07.12.2026 (срок хранения — 7 дн.)",
            viewModel.NewExpiresHint);

        viewModel.NewFlower = viewModel.FlowerOptions.Single(o => o.Name == "Хризантема");
        Assert.Equal(
            "Годен до: 05.12.2026 (срок хранения — 5 дн.)",
            viewModel.NewExpiresHint);

        viewModel.NewArrivedOnText = "31.02.2026";
        Assert.Equal(string.Empty, viewModel.NewExpiresHint);

        viewModel.NewArrivedOnText = "01.12.2026";
        Assert.Equal(
            "Годен до: 05.12.2026 (срок хранения — 5 дн.)",
            viewModel.NewExpiresHint);

        viewModel.NewFlower = null;
        Assert.Equal(string.Empty, viewModel.NewExpiresHint);
    }

    [Fact]
    public void Add_ValidBatch_ComputesExpiresStoresKopecksAndClearsFields()
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewFlower = viewModel.FlowerOptions.Single(o => o.Name == "Роза");
        viewModel.NewSupplier = viewModel.SupplierOptions.Single(o => o.Name == "Цветторг");
        viewModel.NewQuantityText = "20";
        viewModel.NewArrivedOnText = "01.12.2026";
        viewModel.NewPurchasePriceText = "70,50";
        viewModel.NewNote = "  утренний привоз  ";

        viewModel.AddCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        FlowerBatch saved = Assert.Single(_batches.Batches);
        Assert.Equal(1, saved.FlowerId);
        Assert.Equal(2, saved.SupplierId);
        Assert.Equal(20, saved.Quantity);
        Assert.Equal(20, saved.Remaining);
        Assert.Equal(new DateOnly(2026, 12, 1), saved.ArrivedOn);
        Assert.Equal(new DateOnly(2026, 12, 7), saved.ExpiresOn);
        Assert.Equal(70_50, saved.PurchasePriceKopecks);
        Assert.Equal("утренний привоз", saved.Note);

        Assert.Equal(string.Empty, viewModel.NewQuantityText);
        Assert.Equal(string.Empty, viewModel.NewPurchasePriceText);
        Assert.Equal(string.Empty, viewModel.NewNote);

        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal("Роза", row.FlowerName);
        Assert.Equal("Цветторг", row.SupplierName);
        Assert.Equal("01.12.2026", row.ArrivedText);
        Assert.Equal("07.12.2026", row.ExpiresText);
        Assert.Equal("70,50 ₽", row.PurchasePriceText);
    }

    [Fact]
    public void Add_WithoutFlower_ShowsErrorAndAddsNothing()
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewFlower = null;
        viewModel.NewQuantityText = "20";
        viewModel.NewPurchasePriceText = "70,00";

        viewModel.AddCommand.Execute(null);

        Assert.False(string.IsNullOrWhiteSpace(viewModel.ValidationSummary));
        Assert.Empty(_batches.Batches);
    }

    [Fact]
    public void Add_WithoutSupplier_ShowsErrorAndAddsNothing()
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewSupplier = null;
        viewModel.NewQuantityText = "20";
        viewModel.NewPurchasePriceText = "70,00";

        viewModel.AddCommand.Execute(null);

        Assert.False(string.IsNullOrWhiteSpace(viewModel.ValidationSummary));
        Assert.Empty(_batches.Batches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("abc")]
    [InlineData("2,5")]
    public void Add_InvalidQuantity_ShowsErrorAndAddsNothing(string quantity)
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewQuantityText = quantity;
        viewModel.NewPurchasePriceText = "70,00";

        viewModel.AddCommand.Execute(null);

        Assert.False(string.IsNullOrWhiteSpace(viewModel.ValidationSummary));
        Assert.Empty(_batches.Batches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("31.02.2026")]
    [InlineData("2026-12-01")]
    [InlineData("1.12.26")]
    public void Add_InvalidDate_ShowsErrorAndAddsNothing(string date)
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewQuantityText = "20";
        viewModel.NewArrivedOnText = date;
        viewModel.NewPurchasePriceText = "70,00";

        viewModel.AddCommand.Execute(null);

        Assert.False(string.IsNullOrWhiteSpace(viewModel.ValidationSummary));
        Assert.Empty(_batches.Batches);
    }

    [Theory]
    [InlineData("")]
    [InlineData("семьдесят")]
    [InlineData("-5")]
    public void Add_InvalidPrice_ShowsErrorAndAddsNothing(string price)
    {
        SeedReferences();
        BatchesViewModel viewModel = Create();
        viewModel.NewQuantityText = "20";
        viewModel.NewPurchasePriceText = price;

        viewModel.AddCommand.Execute(null);

        Assert.False(string.IsNullOrWhiteSpace(viewModel.ValidationSummary));
        Assert.Empty(_batches.Batches);
    }

    [Fact]
    public void WriteOffCommand_DisabledWithoutSelectedBatch_EnabledAfterSelection()
    {
        SeedReferences();
        SeedBatch();
        BatchesViewModel viewModel = Create();

        Assert.False(viewModel.WriteOffCommand.CanExecute(null));

        viewModel.SelectedBatch = Assert.Single(viewModel.Batches);
        Assert.True(viewModel.WriteOffCommand.CanExecute(null));

        viewModel.SelectedBatch = null;
        Assert.False(viewModel.WriteOffCommand.CanExecute(null));
    }

    [Fact]
    public void WriteOff_Valid_ReducesRemainingInRepositoryAndRow_AndClearsFields()
    {
        SeedReferences();
        SeedBatch(quantity: 20, remaining: 20);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = Assert.Single(viewModel.Batches);
        viewModel.WriteOffQuantityText = "3";
        viewModel.WriteOffReasonText = "  бой  ";

        viewModel.WriteOffCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(17, _batches.Batches[0].Remaining);
        Assert.Equal(17, viewModel.Batches[0].Remaining);
        Assert.Equal(20, viewModel.Batches[0].Quantity);
        Assert.Equal(string.Empty, viewModel.WriteOffQuantityText);
        Assert.Equal(string.Empty, viewModel.WriteOffReasonText);

        BatchesViewModel.WriteOffItemViewModel row =
            Assert.Single(viewModel.WriteOffs);
        Assert.Equal(new DateOnly(2026, 12, 18), row.Date);
        Assert.Equal("18.12.2026", row.DateText);
        Assert.Equal(3, row.Quantity);
        Assert.Equal("бой", row.Reason);
    }

    [Fact]
    public void WriteOff_AllRemaining_BatchStaysInListWithZeroText()
    {
        SeedReferences();
        SeedBatch(quantity: 5, remaining: 5);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = Assert.Single(viewModel.Batches);
        viewModel.WriteOffQuantityText = "5";
        viewModel.WriteOffReasonText = "потеря";

        viewModel.WriteOffCommand.Execute(null);

        BatchesViewModel.BatchItemViewModel row = Assert.Single(viewModel.Batches);
        Assert.Equal(0, row.Remaining);
        Assert.Equal(5, row.Quantity);
        Assert.Equal("0 (закончилась)", row.RemainingText);
        Assert.Equal(0, _batches.Batches[0].Remaining);
    }

    [Fact]
    public void WriteOff_MoreThanRemaining_ShowsExactErrorAndChangesNothing()
    {
        SeedReferences();
        SeedBatch(quantity: 20, remaining: 4);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = Assert.Single(viewModel.Batches);
        viewModel.WriteOffQuantityText = "5";
        viewModel.WriteOffReasonText = "бой";

        viewModel.WriteOffCommand.Execute(null);

        Assert.Equal(
            "Нельзя списать больше остатка (остаток 4 шт.).",
            viewModel.ValidationSummary);
        Assert.Equal(4, _batches.Batches[0].Remaining);
        Assert.Equal(4, viewModel.Batches[0].Remaining);
        Assert.Empty(_batches.WriteOffs);
        Assert.Empty(viewModel.WriteOffs);
        Assert.Equal("5", viewModel.WriteOffQuantityText);
        Assert.Equal("бой", viewModel.WriteOffReasonText);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("2,5")]
    public void WriteOff_InvalidQuantity_ShowsErrorAndChangesNothing(string quantity)
    {
        SeedReferences();
        SeedBatch(quantity: 20, remaining: 20);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = Assert.Single(viewModel.Batches);
        viewModel.WriteOffQuantityText = quantity;
        viewModel.WriteOffReasonText = "бой";

        viewModel.WriteOffCommand.Execute(null);

        Assert.False(string.IsNullOrWhiteSpace(viewModel.ValidationSummary));
        Assert.Equal(20, _batches.Batches[0].Remaining);
        Assert.Equal(20, viewModel.Batches[0].Remaining);
        Assert.Empty(_batches.WriteOffs);
        Assert.Empty(viewModel.WriteOffs);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void WriteOff_EmptyReason_ShowsErrorAndChangesNothing(string reason)
    {
        SeedReferences();
        SeedBatch(quantity: 20, remaining: 20);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = Assert.Single(viewModel.Batches);
        viewModel.WriteOffQuantityText = "1";
        viewModel.WriteOffReasonText = reason;

        viewModel.WriteOffCommand.Execute(null);

        Assert.False(string.IsNullOrWhiteSpace(viewModel.ValidationSummary));
        Assert.Equal(20, _batches.Batches[0].Remaining);
        Assert.Equal(20, viewModel.Batches[0].Remaining);
        Assert.Empty(_batches.WriteOffs);
        Assert.Empty(viewModel.WriteOffs);
    }

    [Fact]
    public void History_ShowsSelectedBatchOnly_AndAllWhenNothingSelected()
    {
        SeedReferences();
        SeedBatch(id: 1, quantity: 10, remaining: 10);
        SeedBatch(id: 2, quantity: 10, remaining: 10);
        _batches.WriteOff(1, 1, "бой", new DateOnly(2026, 12, 16));
        _batches.WriteOff(2, 2, "потеря", new DateOnly(2026, 12, 17));

        BatchesViewModel viewModel = Create();

        Assert.Equal(
            new[] { "потеря", "бой" },
            viewModel.WriteOffs.Select(w => w.Reason).ToArray());

        viewModel.SelectedBatch = viewModel.Batches.Single(b => b.Id == 1);
        Assert.Equal("бой", Assert.Single(viewModel.WriteOffs).Reason);

        viewModel.SelectedBatch = viewModel.Batches.Single(b => b.Id == 2);
        Assert.Equal("потеря", Assert.Single(viewModel.WriteOffs).Reason);

        viewModel.SelectedBatch = null;
        Assert.Equal(2, viewModel.WriteOffs.Count);
    }

    [Fact]
    public void Reload_PreservesSelectedBatchById()
    {
        SeedReferences();
        SeedBatch(id: 1, quantity: 10, remaining: 10);
        SeedBatch(id: 2, quantity: 10, remaining: 10);
        BatchesViewModel viewModel = Create();
        viewModel.SelectedBatch = viewModel.Batches.Single(b => b.Id == 2);

        SeedBatch(id: 3, quantity: 5, remaining: 5);
        viewModel.Reload();

        Assert.Equal(3, viewModel.Batches.Count);
        Assert.NotNull(viewModel.SelectedBatch);
        Assert.Equal(2, viewModel.SelectedBatch!.Id);
    }
}
