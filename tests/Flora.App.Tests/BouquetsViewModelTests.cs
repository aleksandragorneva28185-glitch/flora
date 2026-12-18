using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Каталог букетов: добавление, изменение, удаление, состав (цветок —
/// количество), цена готового вручную или по составу, цена сборки
/// по текущим остаткам с уценкой, валидации.
/// </summary>
public class BouquetsViewModelTests
{
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakePackagingRepository _packaging = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeSupplierRepository _suppliers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private BouquetsViewModel Create() =>
        new(_bouquets, _flowers, _packaging, _batches, _settings, _clock);

    private void Seed()
    {
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        _flowers.Flowers.Add(new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5 });
        _packaging.Packagings.Add(new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 });
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        // Сегодня 18.12.2026: партия розы 19.12 — дней 2 → уценка 20 % (120,00);
        // партия розы 25.12 — свежая (150,00); хризантема 25.12 — свежая (80,00).
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 5,
            ArrivedOn = new DateOnly(2026, 12, 13), ExpiresOn = new DateOnly(2026, 12, 19),
            PurchasePriceKopecks = 70_00,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 19), ExpiresOn = new DateOnly(2026, 12, 25),
            PurchasePriceKopecks = 70_00,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = 2, SupplierId = 1, Quantity = 10, Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 21), ExpiresOn = new DateOnly(2026, 12, 25),
            PurchasePriceKopecks = 40_00,
        });
    }

    private static Bouquet NewBouquet(
        long id, string name, BouquetKind kind, long? price = null, Packaging? packaging = null)
    {
        var bouquet = new Bouquet
        {
            Id = id,
            Name = name,
            Kind = kind,
            PriceKopecks = price,
            Packaging = packaging,
            PackagingId = packaging?.Id,
        };
        return bouquet;
    }

    private void AddLine(BouquetsViewModel viewModel, string flowerName, string quantityText)
    {
        viewModel.NewCompositionFlower =
            viewModel.FlowerOptions.Single(f => f.Name == flowerName);
        viewModel.NewCompositionQuantityText = quantityText;
        viewModel.AddCompositionLineCommand.Execute(null);
    }

    [Fact]
    public void Constructor_LoadsCatalog_WithComputedPriceForCustom_AndOptions()
    {
        Seed();
        Flower rose = _flowers.Flowers[0];
        Flower chrys = _flowers.Flowers[1];
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
            Packaging = _packaging.Packagings[0], PackagingId = 1,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 5 } },
        });
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 2, Name = "Сборка", Kind = BouquetKind.Custom,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 2 } },
        });

        BouquetsViewModel viewModel = Create();

        Assert.Equal(2, viewModel.FlowerOptions.Count);
        Assert.Equal(2, viewModel.PackagingOptions.Count);
        Assert.Equal("— без упаковки —", viewModel.PackagingOptions[0].Name);
        Assert.Null(viewModel.PackagingOptions[0].Id);
        Assert.Equal("Крафт", viewModel.PackagingOptions[1].Name);

        BouquetsViewModel.BouquetItemViewModel ready =
            viewModel.Bouquets.Single(b => b.Name == "Нежность");
        Assert.Equal("готовый", ready.KindText);
        Assert.Equal("Роза ×5", ready.CompositionText);
        Assert.Equal("Крафт", ready.PackagingText);
        Assert.Equal(MoneyText.Format(2_500_00), ready.PriceText);

        BouquetsViewModel.BouquetItemViewModel custom =
            viewModel.Bouquets.Single(b => b.Name == "Сборка");
        Assert.Equal("в сборке", custom.KindText);
        Assert.Equal(MoneyText.Format(240_00), custom.PriceText); // 2 × 120,00 — уценённая партия первой
    }

    [Fact]
    public void Constructor_Defaults_ReadyKind_NoPackaging_AndNoCompositionHint()
    {
        Seed();
        BouquetsViewModel viewModel = Create();

        Assert.Equal(BouquetKind.Ready, viewModel.EditKind.Kind);
        Assert.True(viewModel.IsPriceEditable);
        Assert.Null(viewModel.EditPackaging!.Id);
        Assert.NotNull(viewModel.NewCompositionFlower);
        Assert.Equal("Роза", viewModel.NewCompositionFlower!.Name);
        Assert.Equal("1", viewModel.NewCompositionQuantityText);
        Assert.Equal("Состав не задан.", viewModel.PriceHint);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(null));
        Assert.False(viewModel.RemoveCompositionLineCommand.CanExecute(null));
    }

    [Fact]
    public void Add_ReadyWithManualPrice_StoresBouquetCompositionPackagingAndResetsForm()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "Нежность";
        AddLine(viewModel, "Роза", "5");
        AddLine(viewModel, "Хризантема", "3");
        viewModel.EditPackaging = viewModel.PackagingOptions.Single(p => p.Id == 1);
        viewModel.EditPriceText = "2 500,00";
        viewModel.EditNote = "  хит продаж  ";

        viewModel.AddCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal("Нежность", saved.Name);
        Assert.Equal(BouquetKind.Ready, saved.Kind);
        Assert.Equal(2_500_00, saved.PriceKopecks);
        Assert.Equal(1, saved.PackagingId);
        Assert.Equal("хит продаж", saved.Note);
        Assert.Equal(2, saved.Items.Count);
        Assert.Contains(saved.Items, i => i.FlowerId == 1 && i.Quantity == 5);
        Assert.Contains(saved.Items, i => i.FlowerId == 2 && i.Quantity == 3);

        Assert.Equal(string.Empty, viewModel.EditName);
        Assert.Equal(string.Empty, viewModel.EditPriceText);
        Assert.Equal(string.Empty, viewModel.EditNote);
        Assert.Empty(viewModel.Composition);
        Assert.Null(viewModel.EditPackaging!.Id);
        Assert.Equal(BouquetKind.Ready, viewModel.EditKind.Kind);
        Assert.Equal("Состав не задан.", viewModel.PriceHint);

        BouquetsViewModel.BouquetItemViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("Нежность", row.Name);
        Assert.Equal("готовый", row.KindText);
        Assert.Equal("Роза ×5, Хризантема ×3", row.CompositionText);
        Assert.Equal("Крафт", row.PackagingText);
        Assert.Equal(MoneyText.Format(2_500_00), row.PriceText);
    }

    [Fact]
    public void Add_ReadyByComposition_CalcFillsPrice_AndSavesComputedPrice()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "По составу";
        AddLine(viewModel, "Роза", "5");
        AddLine(viewModel, "Хризантема", "3");
        viewModel.EditPackaging = viewModel.PackagingOptions.Single(p => p.Id == 1);

        // 5 × 150,00 + 3 × 80,00 + 120,00 = 1 110,00
        Assert.Equal($"По составу: {MoneyText.Format(1_110_00)}", viewModel.PriceHint);

        viewModel.CalcByCompositionCommand.Execute(null);

        Assert.Equal("1110,00", viewModel.EditPriceText);

        viewModel.AddCommand.Execute(null);

        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal(1_110_00, saved.PriceKopecks);
        Assert.Equal(MoneyText.Format(1_110_00), Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void CalcByComposition_CustomKindOrEmptyComposition_ShowsError()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.CalcByCompositionCommand.Execute(null);
        Assert.Equal("Состав пуст — добавьте цветы.", viewModel.ValidationSummary);

        AddLine(viewModel, "Роза", "2");
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        viewModel.CalcByCompositionCommand.Execute(null);

        Assert.Equal("Цена по составу — только для готового букета.", viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_Custom_PriceIsNull_AndRowPriceComputedFromStockWithDiscount()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "Сборка";
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        Assert.False(viewModel.IsPriceEditable);
        AddLine(viewModel, "Роза", "2");

        Assert.Equal($"По остаткам: {MoneyText.Format(240_00)}", viewModel.PriceHint);

        viewModel.AddCommand.Execute(null);

        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal(BouquetKind.Custom, saved.Kind);
        Assert.Null(saved.PriceKopecks);

        BouquetsViewModel.BouquetItemViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal(MoneyText.Format(240_00), row.PriceText);
    }

    [Fact]
    public void Add_Custom_NotEnoughOnStock_HintAndDashPrice()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "Много роз";
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        AddLine(viewModel, "Роза", "20"); // суммарный остаток роз — 15

        Assert.Equal("По остаткам: не хватает цветов.", viewModel.PriceHint);

        viewModel.AddCommand.Execute(null);

        Assert.Equal("—", Assert.Single(viewModel.Bouquets).PriceText);
        Assert.Null(Assert.Single(_bouquets.Bouquets).PriceKopecks);
    }

    [Fact]
    public void Add_Custom_WithPackaging_IncludesPackagingPriceInStockPrice()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "С упаковкой";
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        AddLine(viewModel, "Роза", "2");
        viewModel.EditPackaging = viewModel.PackagingOptions.Single(p => p.Id == 1);

        // 2 × 120,00 + 120,00 = 360,00
        Assert.Equal($"По остаткам: {MoneyText.Format(360_00)}", viewModel.PriceHint);
    }

    [Fact]
    public void Add_Validation_AllBranches()
    {
        Seed();
        BouquetsViewModel viewModel = Create();

        // Пустое имя.
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Введите название букета.", viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);

        // Пустой состав.
        viewModel.EditName = "Нежность";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Добавьте хотя бы один цветок в состав.", viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);

        // Готовая с пустой и мусорной ценой.
        AddLine(viewModel, "Роза", "5");
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Цена — число рублей, например 2 500,00.", viewModel.ValidationSummary);
        viewModel.EditPriceText = "дорого";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Цена — число рублей, например 2 500,00.", viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);

        // Дубль имени — после успешного добавления.
        viewModel.EditPriceText = "2 500,00";
        viewModel.AddCommand.Execute(null);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Single(_bouquets.Bouquets);
        viewModel.EditName = "нежность";
        AddLine(viewModel, "Роза", "1");
        viewModel.EditPriceText = "100,00";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Букет «нежность» уже есть в каталоге.", viewModel.ValidationSummary);
        Assert.Single(_bouquets.Bouquets);
    }

    [Fact]
    public void AddCompositionLine_Validation_AndDuplicateFlower()
    {
        Seed();
        BouquetsViewModel viewModel = Create();

        viewModel.NewCompositionFlower = null;
        viewModel.AddCompositionLineCommand.Execute(null);
        Assert.Equal("Выберите цветок для состава.", viewModel.ValidationSummary);

        viewModel.NewCompositionFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        foreach (string bad in new[] { "", "0", "-2", "abc", "1,5" })
        {
            viewModel.NewCompositionQuantityText = bad;
            viewModel.AddCompositionLineCommand.Execute(null);
            Assert.Equal("Количество — целое число больше нуля.", viewModel.ValidationSummary);
            Assert.Empty(viewModel.Composition);
        }

        viewModel.NewCompositionQuantityText = "3";
        viewModel.AddCompositionLineCommand.Execute(null);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Single(viewModel.Composition);
        Assert.Equal(3, viewModel.Composition[0].Quantity);
        Assert.Equal("1", viewModel.NewCompositionQuantityText);

        // Тот же цветок второй раз — отказ.
        viewModel.NewCompositionFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        viewModel.NewCompositionQuantityText = "2";
        viewModel.AddCompositionLineCommand.Execute(null);
        Assert.Equal(
            "Цветок «Роза» уже есть в составе — уберите строку и добавьте заново.",
            viewModel.ValidationSummary);
        Assert.Single(viewModel.Composition);
    }

    [Fact]
    public void RemoveCompositionLine_RemovesSelected_AndUpdatesHint()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "2");
        AddLine(viewModel, "Хризантема", "1");
        viewModel.SelectedCompositionLine = viewModel.Composition[0];
        Assert.True(viewModel.RemoveCompositionLineCommand.CanExecute(null));

        viewModel.RemoveCompositionLineCommand.Execute(null);

        Assert.Single(viewModel.Composition);
        Assert.Equal("Хризантема", viewModel.Composition[0].FlowerName);
        Assert.False(viewModel.RemoveCompositionLineCommand.CanExecute(null));
        Assert.Equal($"По составу: {MoneyText.Format(80_00)}", viewModel.PriceHint);

        viewModel.SelectedCompositionLine = viewModel.Composition[0];
        viewModel.RemoveCompositionLineCommand.Execute(null);
        Assert.Empty(viewModel.Composition);
        Assert.Equal("Состав не задан.", viewModel.PriceHint);
    }

    [Fact]
    public void SelectBouquet_LoadsFormAndComposition_AndSaveUpdates()
    {
        Seed();
        Flower rose = _flowers.Flowers[0];
        Flower chrys = _flowers.Flowers[1];
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Note = "хит",
            Packaging = _packaging.Packagings[0],
            PackagingId = 1,
            Items =
            {
                new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 5 },
                new BouquetItem { Flower = chrys, FlowerId = chrys.Id, Quantity = 3 },
            },
        });
        BouquetsViewModel viewModel = Create();

        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);

        Assert.True(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.True(viewModel.DeleteCommand.CanExecute(null));
        Assert.Equal("Нежность", viewModel.EditName);
        Assert.Equal(BouquetKind.Ready, viewModel.EditKind.Kind);
        Assert.Equal(1, viewModel.EditPackaging!.Id);
        Assert.Equal("2500,00", viewModel.EditPriceText);
        Assert.Equal("хит", viewModel.EditNote);
        Assert.Equal(2, viewModel.Composition.Count);
        Assert.Contains(viewModel.Composition, c => c.FlowerName == "Роза" && c.Quantity == 5);
        Assert.Contains(viewModel.Composition, c => c.FlowerName == "Хризантема" && c.Quantity == 3);

        viewModel.EditName = "Нежность 2";
        viewModel.EditPriceText = "2 700,00";
        viewModel.SelectedCompositionLine =
            viewModel.Composition.Single(c => c.FlowerName == "Хризантема");
        viewModel.RemoveCompositionLineCommand.Execute(null);
        AddLine(viewModel, "Хризантема", "4");

        viewModel.SaveChangesCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal("Нежность 2", saved.Name);
        Assert.Equal(2_700_00, saved.PriceKopecks);
        Assert.Equal(2, saved.Items.Count);
        Assert.Contains(saved.Items, i => i.FlowerId == 1 && i.Quantity == 5);
        Assert.Contains(saved.Items, i => i.FlowerId == 2 && i.Quantity == 4);
        Assert.Equal(MoneyText.Format(2_700_00), Assert.Single(viewModel.Bouquets).PriceText);
        Assert.Equal("Нежность 2", viewModel.SelectedBouquet!.Name);
    }

    [Fact]
    public void ChangeKindToCustom_DisablesPrice_AndSaveStoresNullPrice_WithStockPrice()
    {
        Seed();
        Flower rose = _flowers.Flowers[0];
        Flower chrys = _flowers.Flowers[1];
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Packaging = _packaging.Packagings[0],
            PackagingId = 1,
            Items =
            {
                new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 5 },
                new BouquetItem { Flower = chrys, FlowerId = chrys.Id, Quantity = 3 },
            },
        });
        BouquetsViewModel viewModel = Create();
        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);

        Assert.False(viewModel.IsPriceEditable);

        viewModel.SaveChangesCommand.Execute(null);

        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal(BouquetKind.Custom, saved.Kind);
        Assert.Null(saved.PriceKopecks);

        // 5 × 120,00 (уценённая партия) + 3 × 80,00 + 120,00 (упаковка) = 960,00
        BouquetsViewModel.BouquetItemViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal(MoneyText.Format(960_00), row.PriceText);
    }

    [Fact]
    public void Delete_FreeRemoves_AndInUseShowsReason()
    {
        Seed();
        _bouquets.Bouquets.Add(NewBouquet(1, "Нежность", BouquetKind.Ready, 2_500_00));
        _bouquets.Bouquets.Add(NewBouquet(2, "Сборка", BouquetKind.Custom));
        BouquetsViewModel viewModel = Create();

        // Свободный букет удаляется.
        viewModel.SelectedBouquet = viewModel.Bouquets.Single(b => b.Name == "Нежность");
        viewModel.DeleteCommand.Execute(null);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Single(_bouquets.Bouquets);
        Assert.Null(viewModel.SelectedBouquet);

        // Используемый в заказах — отказ с причиной.
        _bouquets.InUseResult = DeleteResult.InUse("букет используется в заказах");
        viewModel.SelectedBouquet = viewModel.Bouquets.Single(b => b.Name == "Сборка");
        viewModel.DeleteCommand.Execute(null);
        Assert.Equal("Удаление запрещено: букет используется в заказах.", viewModel.ValidationSummary);
        Assert.Single(_bouquets.Bouquets);
    }

    [Fact]
    public void NewCommand_ResetsFormAndSelection()
    {
        Seed();
        _bouquets.Bouquets.Add(NewBouquet(1, "Нежность", BouquetKind.Ready, 2_500_00));
        BouquetsViewModel viewModel = Create();
        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);
        AddLine(viewModel, "Роза", "3");
        viewModel.EditName = "Изменённое";

        viewModel.NewCommand.Execute(null);

        Assert.Null(viewModel.SelectedBouquet);
        Assert.Equal(string.Empty, viewModel.EditName);
        Assert.Empty(viewModel.Composition);
        Assert.Equal(BouquetKind.Ready, viewModel.EditKind.Kind);
        Assert.Equal("Состав не задан.", viewModel.PriceHint);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
    }

    [Fact]
    public void Reload_RecalculatesCustomPrice_WhenClockMovesAndBatchExpires()
    {
        Seed();
        Flower rose = _flowers.Flowers[0];
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Сборка", Kind = BouquetKind.Custom,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 5 } },
        });
        BouquetsViewModel viewModel = Create();
        // 18.12: 5 × 120,00 (уценённая партия) = 600,00
        Assert.Equal(MoneyText.Format(600_00), Assert.Single(viewModel.Bouquets).PriceText);

        // 20.12: партия 19.12 завяла и в расчёт не идёт; остаётся свежая 150,00 → 5 × 150,00
        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        Assert.Equal(MoneyText.Format(750_00), Assert.Single(viewModel.Bouquets).PriceText);
    }
}
