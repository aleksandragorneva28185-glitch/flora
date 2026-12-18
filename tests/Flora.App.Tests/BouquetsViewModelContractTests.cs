using Flora.App.Presentation;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт BouquetsViewModel шага 6: опции и форма, состав букета,
/// подсказка цены, расчёт по составу и остаткам, валидации, добавление,
/// редактирование, смена типа, удаление, сброс и пересчёт по дате/настройкам.
/// </summary>
public class BouquetsViewModelContractTests
{
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakePackagingRepository _packaging = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private BouquetsViewModel Create() =>
        new(_bouquets, _flowers, _packaging, _batches, _settings, _clock);

    private void Seed()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        _flowers.Flowers.Add(new Flower
        {
            Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5,
        });
        _packaging.Packagings.Add(new Packaging
        {
            Id = 1, Name = "Крафт", PriceKopecks = 120_00,
        });
        // 18.12.2026: роза 19.12 — дней 2 (уценка 20 % → 120,00);
        // роза 25.12 — свежая 150,00; хризантема 25.12 — свежая 80,00.
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 5,
            ArrivedOn = new DateOnly(2026, 12, 13),
            ExpiresOn = new DateOnly(2026, 12, 19),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 19),
            ExpiresOn = new DateOnly(2026, 12, 25),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = 2, SupplierId = 1, Quantity = 10, Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 21),
            ExpiresOn = new DateOnly(2026, 12, 25),
        });
    }

    private static void AddLine(BouquetsViewModel viewModel, string flowerName, string quantityText)
    {
        viewModel.NewCompositionFlower =
            viewModel.FlowerOptions.Single(f => f.Name == flowerName);
        viewModel.NewCompositionQuantityText = quantityText;
        viewModel.AddCompositionLineCommand.Execute(null);
    }

    private void SeedReadyBouquet(long id = 1, string name = "Нежность")
    {
        Flower rose = _flowers.Flowers.Single(f => f.Name == "Роза");
        Flower chrys = _flowers.Flowers.Single(f => f.Name == "Хризантема");
        Packaging kraft = _packaging.Packagings.Single(p => p.Name == "Крафт");
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = id,
            Name = name,
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Note = "хит",
            Packaging = kraft,
            PackagingId = kraft.Id,
            Items =
            {
                new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 5 },
                new BouquetItem { Flower = chrys, FlowerId = chrys.Id, Quantity = 3 },
            },
        });
    }

    [Fact]
    public void Constructor_LoadsOptionsAndDefaults()
    {
        Seed();
        BouquetsViewModel viewModel = Create();

        Assert.Equal(new[] { "готовый", "в сборке" }, viewModel.KindOptions.Select(k => k.Label).ToArray());
        Assert.Equal(BouquetKind.Ready, viewModel.KindOptions[0].Kind);
        Assert.Equal(BouquetKind.Custom, viewModel.KindOptions[1].Kind);

        Assert.Equal(2, viewModel.PackagingOptions.Count);
        Assert.Null(viewModel.PackagingOptions[0].Id);
        Assert.Equal("— без упаковки —", viewModel.PackagingOptions[0].Name);
        Assert.Equal(0, viewModel.PackagingOptions[0].PriceKopecks);
        Assert.Equal("Крафт", viewModel.PackagingOptions[1].Name);
        Assert.Equal(120_00, viewModel.PackagingOptions[1].PriceKopecks);

        Assert.Equal(2, viewModel.FlowerOptions.Count);
        BouquetsViewModel.FlowerOption rose =
            viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        Assert.Equal(150_00, rose.PriceKopecks);

        Assert.Empty(viewModel.Composition);
        Assert.Empty(viewModel.Bouquets);
        Assert.Null(viewModel.SelectedBouquet);
        Assert.Equal(BouquetKind.Ready, viewModel.EditKind.Kind);
        Assert.True(viewModel.IsPriceEditable);
        Assert.Null(viewModel.EditPackaging!.Id);
        Assert.NotNull(viewModel.NewCompositionFlower);
        Assert.Equal("Роза", viewModel.NewCompositionFlower!.Name);
        Assert.Equal("1", viewModel.NewCompositionQuantityText);
        Assert.Equal("Состав не задан.", viewModel.PriceHint);
        Assert.True(viewModel.NewCommand.CanExecute(null));
        Assert.True(viewModel.AddCommand.CanExecute(null));
        Assert.True(viewModel.AddCompositionLineCommand.CanExecute(null));
        Assert.True(viewModel.CalcByCompositionCommand.CanExecute(null));
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(null));
        Assert.False(viewModel.RemoveCompositionLineCommand.CanExecute(null));
    }

    [Fact]
    public void Add_ReadyManual_StoresFieldsAndResetsForm()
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
        Assert.Equal("1", viewModel.NewCompositionQuantityText);

        BouquetsViewModel.BouquetItemViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("Нежность", row.Name);
        Assert.Equal("готовый", row.KindText);
        Assert.Equal("Роза ×5, Хризантема ×3", row.CompositionText);
        Assert.Equal("Крафт", row.PackagingText);
        Assert.Equal("2\u00A0500,00 ₽", row.PriceText);
        Assert.Equal("хит продаж", row.NoteText);
    }

    [Fact]
    public void CalcByComposition_Ready_FillsPriceAndSavesComputedPrice()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "По составу";
        AddLine(viewModel, "Роза", "5");
        AddLine(viewModel, "Хризантема", "3");
        viewModel.EditPackaging = viewModel.PackagingOptions.Single(p => p.Id == 1);

        Assert.Equal("По составу: 1\u00A0110,00 ₽", viewModel.PriceHint);

        viewModel.CalcByCompositionCommand.Execute(null);

        Assert.Equal("1110,00", viewModel.EditPriceText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);

        viewModel.AddCommand.Execute(null);

        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal(1_110_00, saved.PriceKopecks);
        Assert.Equal("1\u00A0110,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void CalcByComposition_EmptyOrCustom_ShowsExactErrors()
    {
        Seed();
        BouquetsViewModel viewModel = Create();

        viewModel.CalcByCompositionCommand.Execute(null);
        Assert.Equal("Состав пуст — добавьте цветы.", viewModel.ValidationSummary);

        AddLine(viewModel, "Роза", "2");
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        viewModel.CalcByCompositionCommand.Execute(null);

        Assert.Equal(
            "Цена по составу — только для готового букета.",
            viewModel.ValidationSummary);
    }

    [Fact]
    public void Add_Custom_IgnoresPriceField_StoresNull_AndShowsStockPrice()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "Сборка";
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        Assert.False(viewModel.IsPriceEditable);
        AddLine(viewModel, "Роза", "2");
        viewModel.EditPriceText = "мусор";
        Assert.Equal("По остаткам: 240,00 ₽", viewModel.PriceHint);

        viewModel.AddCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal(BouquetKind.Custom, saved.Kind);
        Assert.Null(saved.PriceKopecks);

        BouquetsViewModel.BouquetItemViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal("240,00 ₽", row.PriceText);
    }

    [Fact]
    public void Add_Custom_NotEnoughStock_ShowsHintAndDashPrice()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "Много роз";
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        AddLine(viewModel, "Роза", "20");

        Assert.Equal("По остаткам: не хватает цветов.", viewModel.PriceHint);

        viewModel.AddCommand.Execute(null);

        Assert.Equal("—", Assert.Single(viewModel.Bouquets).PriceText);
        Assert.Null(Assert.Single(_bouquets.Bouquets).PriceKopecks);
    }

    [Fact]
    public void Add_Custom_WithPackaging_IncludesPackagingPrice()
    {
        Seed();
        BouquetsViewModel viewModel = Create();
        viewModel.EditName = "С упаковкой";
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        AddLine(viewModel, "Роза", "2");
        viewModel.EditPackaging = viewModel.PackagingOptions.Single(p => p.Id == 1);

        Assert.Equal("По остаткам: 360,00 ₽", viewModel.PriceHint);

        viewModel.AddCommand.Execute(null);

        Assert.Equal("360,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void Add_Validation_AllBranches()
    {
        Seed();
        BouquetsViewModel viewModel = Create();

        viewModel.AddCommand.Execute(null);
        Assert.Equal("Введите название букета.", viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);

        viewModel.EditName = "Нежность";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Добавьте хотя бы один цветок в состав.", viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);

        AddLine(viewModel, "Роза", "5");
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Цена — число рублей, например 2 500,00.", viewModel.ValidationSummary);

        viewModel.EditPriceText = "дорого";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Цена — число рублей, например 2 500,00.", viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);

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

        viewModel.EditName = "Сборка";
        AddLine(viewModel, "Роза", "1");
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);
        viewModel.EditPriceText = string.Empty;
        viewModel.AddCommand.Execute(null);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(2, _bouquets.Bouquets.Count);
    }

    [Fact]
    public void AddCompositionLine_ValidationAndDuplicateFlower()
    {
        Seed();
        BouquetsViewModel viewModel = Create();

        viewModel.NewCompositionFlower = null;
        viewModel.AddCompositionLineCommand.Execute(null);
        Assert.Equal("Выберите цветок для состава.", viewModel.ValidationSummary);

        viewModel.NewCompositionFlower =
            viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        foreach (string bad in new[] { "", "0", "-2", "abc", "1,5" })
        {
            viewModel.NewCompositionQuantityText = bad;
            viewModel.AddCompositionLineCommand.Execute(null);
            Assert.Equal(
                "Количество — целое число больше нуля.",
                viewModel.ValidationSummary);
            Assert.Empty(viewModel.Composition);
        }

        viewModel.NewCompositionQuantityText = "3";
        viewModel.AddCompositionLineCommand.Execute(null);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(3, Assert.Single(viewModel.Composition).Quantity);
        Assert.Equal("1", viewModel.NewCompositionQuantityText);

        viewModel.NewCompositionFlower =
            viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        viewModel.NewCompositionQuantityText = "2";
        viewModel.AddCompositionLineCommand.Execute(null);
        Assert.Equal(
            "Цветок «Роза» уже есть в составе — уберите строку и добавьте заново.",
            viewModel.ValidationSummary);
        Assert.Single(viewModel.Composition);
    }

    [Fact]
    public void RemoveCompositionLine_RemovesSelectedAndUpdatesHint()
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
        Assert.Null(viewModel.SelectedCompositionLine);
        Assert.False(viewModel.RemoveCompositionLineCommand.CanExecute(null));
        Assert.Equal("По составу: 80,00 ₽", viewModel.PriceHint);

        viewModel.SelectedCompositionLine = viewModel.Composition[0];
        viewModel.RemoveCompositionLineCommand.Execute(null);
        Assert.Empty(viewModel.Composition);
        Assert.Equal("Состав не задан.", viewModel.PriceHint);
    }

    [Fact]
    public void SelectedBouquet_LoadsFormAndComposition_AndEnablesCommands()
    {
        Seed();
        SeedReadyBouquet();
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
        Assert.True(viewModel.IsPriceEditable);
    }

    [Fact]
    public void SaveChanges_UpdatesBouquetAndReplacesComposition()
    {
        Seed();
        SeedReadyBouquet();
        BouquetsViewModel viewModel = Create();
        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);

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
        Assert.Equal("Нежность 2", viewModel.SelectedBouquet!.Name);
        Assert.Equal("2\u00A0700,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void SaveChanges_ReadyToCustom_StoresNullPrice_AndShowsStockPrice()
    {
        Seed();
        SeedReadyBouquet();
        BouquetsViewModel viewModel = Create();
        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);
        viewModel.EditKind = viewModel.KindOptions.Single(k => k.Kind == BouquetKind.Custom);

        Assert.False(viewModel.IsPriceEditable);
        Assert.Equal("По остаткам: 960,00 ₽", viewModel.PriceHint);

        viewModel.SaveChangesCommand.Execute(null);

        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal(BouquetKind.Custom, saved.Kind);
        Assert.Null(saved.PriceKopecks);

        BouquetsViewModel.BouquetItemViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal("960,00 ₽", row.PriceText);
    }

    [Fact]
    public void Delete_Free_RemovesAndClearsSelection()
    {
        Seed();
        SeedReadyBouquet();
        BouquetsViewModel viewModel = Create();
        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);

        viewModel.DeleteCommand.Execute(null);

        Assert.Empty(_bouquets.Bouquets);
        Assert.Empty(viewModel.Bouquets);
        Assert.Null(viewModel.SelectedBouquet);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_InUse_ShowsForbiddenWithReasonAndKeepsRecord()
    {
        Seed();
        SeedReadyBouquet();
        _bouquets.InUseResult = DeleteResult.InUse("букет используется в заказах");
        BouquetsViewModel viewModel = Create();
        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);

        viewModel.DeleteCommand.Execute(null);

        Assert.Single(_bouquets.Bouquets);
        Assert.Single(viewModel.Bouquets);
        Assert.NotNull(viewModel.SelectedBouquet);
        Assert.Equal(
            "Удаление запрещено: букет используется в заказах.",
            viewModel.ValidationSummary);
    }

    [Fact]
    public void Delete_NotFound_ShowsAlreadyDeletedAndReloads()
    {
        Seed();
        SeedReadyBouquet();
        BouquetsViewModel viewModel = Create();
        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);
        _bouquets.Bouquets.Clear();

        viewModel.DeleteCommand.Execute(null);

        Assert.Equal("Букет уже удалён.", viewModel.ValidationSummary);
        Assert.Empty(viewModel.Bouquets);
        Assert.Null(viewModel.SelectedBouquet);
    }

    [Fact]
    public void NewCommand_ResetsSelectionAndForm()
    {
        Seed();
        SeedReadyBouquet();
        BouquetsViewModel viewModel = Create();
        viewModel.SelectedBouquet = Assert.Single(viewModel.Bouquets);
        AddLine(viewModel, "Роза", "3");
        viewModel.EditName = "Изменённое";

        viewModel.NewCommand.Execute(null);

        Assert.Null(viewModel.SelectedBouquet);
        Assert.Equal(string.Empty, viewModel.EditName);
        Assert.Equal(string.Empty, viewModel.EditPriceText);
        Assert.Equal(string.Empty, viewModel.EditNote);
        Assert.Empty(viewModel.Composition);
        Assert.Equal(BouquetKind.Ready, viewModel.EditKind.Kind);
        Assert.Null(viewModel.EditPackaging!.Id);
        Assert.Equal("Состав не задан.", viewModel.PriceHint);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.DeleteCommand.CanExecute(null));
    }

    [Fact]
    public void Reload_CustomPrice_RecalculatesWhenClockMoves()
    {
        Seed();
        Flower rose = _flowers.Flowers.Single(f => f.Name == "Роза");
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 5 } },
        });
        BouquetsViewModel viewModel = Create();
        Assert.Equal("600,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);

        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        Assert.Equal("750,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void Reload_CustomPrice_RespectsDiscountPercentSetting()
    {
        Seed();
        Flower rose = _flowers.Flowers.Single(f => f.Name == "Роза");
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 2 } },
        });
        _settings.Set(SettingsKeys.DiscountPercent, "0");
        BouquetsViewModel viewModel = Create();
        Assert.Equal("300,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);

        _settings.Set(SettingsKeys.DiscountPercent, "50");
        viewModel.Reload();

        Assert.Equal("150,00 ₽", Assert.Single(viewModel.Bouquets).PriceText);
    }

    [Fact]
    public void Constructor_CustomBouquetWithEmptyComposition_ShowsDashes()
    {
        Seed();
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Пустая сборка",
            Kind = BouquetKind.Custom,
        });
        BouquetsViewModel viewModel = Create();

        BouquetsViewModel.BouquetItemViewModel row = Assert.Single(viewModel.Bouquets);
        Assert.Equal("в сборке", row.KindText);
        Assert.Equal("—", row.CompositionText);
        Assert.Equal("—", row.PriceText);
        Assert.Equal("—", row.NoteText);
    }
}
