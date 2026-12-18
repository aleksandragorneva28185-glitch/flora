using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт BuilderViewModel шага 7: предложения склада и сортировка,
/// доступные цветы и лимит, состав, цена с уценкой/упаковкой, сохранение
/// букета «в сборке», очистка, Reload по IClock и настройкам.
/// </summary>
public class BuilderViewModelContractTests
{
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakePackagingRepository _packaging = new();
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeClientRepository _clients = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private BuilderViewModel Create() =>
        new(_flowers, _packaging, _bouquets, _batches, _clients, _orders, _settings, _clock);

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
        // роза 25.12 — свежая 150,00; хризантема 25.12 — свежая 80,00;
        // 17.12 — завяла, нулевой остаток и неизвестный цветок не предлагаются.
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 5,
            ArrivedOn = new DateOnly(2026, 12, 13), ExpiresOn = new DateOnly(2026, 12, 19),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 19), ExpiresOn = new DateOnly(2026, 12, 25),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = 2, SupplierId = 1, Quantity = 10, Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 21), ExpiresOn = new DateOnly(2026, 12, 25),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 4, FlowerId = 1, SupplierId = 1, Quantity = 3, Remaining = 3,
            ArrivedOn = new DateOnly(2026, 12, 11), ExpiresOn = new DateOnly(2026, 12, 17),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 5, FlowerId = 2, SupplierId = 1, Quantity = 4, Remaining = 0,
            ArrivedOn = new DateOnly(2026, 12, 21), ExpiresOn = new DateOnly(2026, 12, 25),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 6, FlowerId = 99, SupplierId = 1, Quantity = 5, Remaining = 5,
            ArrivedOn = new DateOnly(2026, 12, 21), ExpiresOn = new DateOnly(2026, 12, 25),
        });
    }

    private static void AddLine(BuilderViewModel viewModel, string flowerName, string quantityText)
    {
        viewModel.NewFlower =
            viewModel.FlowerOptions.Single(f => f.Name == flowerName);
        viewModel.NewQuantityText = quantityText;
        viewModel.AddLineCommand.Execute(null);
    }

    [Fact]
    public void Constructor_LoadsOffersWithStatusesDiscountsAvailableFlowersAndDefaults()
    {
        Seed();
        BuilderViewModel viewModel = Create();

        Assert.Equal(3, viewModel.Offers.Count);
        BuilderViewModel.StockOfferViewModel discounted = viewModel.Offers[0];
        Assert.Equal(1, discounted.BatchId);
        Assert.Equal("Роза", discounted.FlowerName);
        Assert.Equal("19.12.2026", discounted.ExpiresText);
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal("уценка 20%", discounted.StatusText);
        Assert.Equal(5, discounted.Remaining);
        Assert.Equal("120,00 ₽", discounted.PriceText);

        BuilderViewModel.StockOfferViewModel fresh = viewModel.Offers[1];
        Assert.Equal(2, fresh.BatchId);
        Assert.Equal("Роза", fresh.FlowerName);
        Assert.Equal("25.12.2026", fresh.ExpiresText);
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal("свежий", fresh.StatusText);
        Assert.Equal(10, fresh.Remaining);
        Assert.Equal("150,00 ₽", fresh.PriceText);

        BuilderViewModel.StockOfferViewModel chrys = viewModel.Offers[2];
        Assert.Equal(3, chrys.BatchId);
        Assert.Equal("Хризантема", chrys.FlowerName);
        Assert.Equal("80,00 ₽", chrys.PriceText);
        Assert.DoesNotContain(viewModel.Offers, o => o.BatchId is 4 or 5 or 6);

        Assert.Equal(2, viewModel.FlowerOptions.Count);
        Assert.Equal(15, viewModel.FlowerOptions.Single(f => f.Name == "Роза").Available);
        Assert.Equal(10, viewModel.FlowerOptions.Single(f => f.Name == "Хризантема").Available);
        Assert.NotNull(viewModel.NewFlower);
        Assert.Equal("Роза", viewModel.NewFlower!.Name);
        Assert.Equal("1", viewModel.NewQuantityText);

        Assert.Equal(2, viewModel.PackagingOptions.Count);
        Assert.Null(viewModel.PackagingOptions[0].Id);
        Assert.Equal("— без упаковки —", viewModel.PackagingOptions[0].Name);
        Assert.Equal(0, viewModel.PackagingOptions[0].PriceKopecks);
        Assert.Equal("Крафт", viewModel.PackagingOptions[1].Name);
        Assert.Null(viewModel.SelectedPackaging!.Id);

        Assert.Empty(viewModel.Composition);
        Assert.Null(viewModel.SelectedLine);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
        Assert.False(viewModel.RemoveLineCommand.CanExecute(null));
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
    }

    [Fact]
    public void Constructor_OffersCoverDiscountedExpiringSoonAndFreshStatuses()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 2, Remaining = 2,
            ExpiresOn = new DateOnly(2026, 12, 19), // дней 2
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 3, Remaining = 3,
            ExpiresOn = new DateOnly(2026, 12, 20), // дней 3
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = 1, SupplierId = 1, Quantity = 4, Remaining = 4,
            ExpiresOn = new DateOnly(2026, 12, 25), // дней 8
        });

        BuilderViewModel viewModel = Create();

        Assert.Equal(3, viewModel.Offers.Count);
        Assert.Equal("уценка 20%", viewModel.Offers[0].StatusText);
        Assert.Equal("120,00 ₽", viewModel.Offers[0].PriceText);
        Assert.Equal(2, viewModel.Offers[0].DaysLeft);

        Assert.Equal("скоро завянет", viewModel.Offers[1].StatusText);
        Assert.Equal("150,00 ₽", viewModel.Offers[1].PriceText);
        Assert.Equal(3, viewModel.Offers[1].DaysLeft);

        Assert.Equal("свежий", viewModel.Offers[2].StatusText);
        Assert.Equal("150,00 ₽", viewModel.Offers[2].PriceText);
        Assert.Equal(8, viewModel.Offers[2].DaysLeft);
    }

    [Fact]
    public void Constructor_OffersSortedByFlowerNameThenExpiresOnThenBatchId()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        _flowers.Flowers.Add(new Flower
        {
            Id = 2, Name = "Астра", PriceKopecks = 100_00, ShelfLifeDays = 7,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 2, Remaining = 2,
            ExpiresOn = new DateOnly(2026, 12, 19),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = 1, SupplierId = 1, Quantity = 4, Remaining = 4,
            ExpiresOn = new DateOnly(2026, 12, 19),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 5,
            ExpiresOn = new DateOnly(2026, 12, 25),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 4, FlowerId = 2, SupplierId = 1, Quantity = 4, Remaining = 4,
            ExpiresOn = new DateOnly(2026, 12, 21),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 5, FlowerId = 2, SupplierId = 1, Quantity = 2, Remaining = 0,
            ExpiresOn = new DateOnly(2026, 12, 21),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 6, FlowerId = 1, SupplierId = 1, Quantity = 3, Remaining = 3,
            ExpiresOn = new DateOnly(2026, 12, 17),
        });

        BuilderViewModel viewModel = Create();

        Assert.Equal(
            new long[] { 4, 1, 3, 2 },
            viewModel.Offers.Select(o => o.BatchId).ToArray());
        Assert.Equal(
            new[] { "Астра", "Роза", "Роза", "Роза" },
            viewModel.Offers.Select(o => o.FlowerName).ToArray());
        Assert.Equal(4, viewModel.FlowerOptions.Single(f => f.Name == "Астра").Available);
        Assert.Equal(11, viewModel.FlowerOptions.Single(f => f.Name == "Роза").Available);
        Assert.Equal("Астра", viewModel.NewFlower!.Name);
    }

    [Fact]
    public void Constructor_NoStock_OffersAndFlowerOptionsEmpty_NewFlowerNull()
    {
        Seed();
        _batches.Batches.Clear();
        BuilderViewModel viewModel = Create();

        Assert.Empty(viewModel.Offers);
        Assert.Empty(viewModel.FlowerOptions);
        Assert.Null(viewModel.NewFlower);
        Assert.Empty(viewModel.Composition);

        viewModel.AddLineCommand.Execute(null);

        Assert.Equal("Выберите цветок.", viewModel.ValidationSummary);
    }

    [Fact]
    public void AddLine_AtAvailableLimit_SucceedsAndSelectsLine()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.NewFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        viewModel.NewQuantityText = "15";

        viewModel.AddLineCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        BuilderViewModel.CompositionLineViewModel line =
            Assert.Single(viewModel.Composition);
        Assert.Equal("Роза", line.FlowerName);
        Assert.Equal(15, line.Quantity);
        Assert.Same(line, viewModel.SelectedLine);
        Assert.True(viewModel.RemoveLineCommand.CanExecute(null));
        Assert.Equal("1", viewModel.NewQuantityText);
        Assert.Equal("2\u00A0100,00 ₽", viewModel.TotalPriceText);
        Assert.Equal(
            "Цветы: 2\u00A0100,00 ₽ · упаковка: — · итог: 2\u00A0100,00 ₽",
            viewModel.PriceSummary);
    }

    [Fact]
    public void AddLine_OverAvailableLimit_ShowsExactErrorAndAddsNothing()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.NewFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        viewModel.NewQuantityText = "16";

        viewModel.AddLineCommand.Execute(null);

        Assert.Equal(
            "Нельзя больше остатка: доступно 15 шт. «Роза».",
            viewModel.ValidationSummary);
        Assert.Empty(viewModel.Composition);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
    }

    [Fact]
    public void AddLine_WithoutFlower_ShowsExactError()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.NewFlower = null;
        viewModel.NewQuantityText = "1";

        viewModel.AddLineCommand.Execute(null);

        Assert.Equal("Выберите цветок.", viewModel.ValidationSummary);
        Assert.Empty(viewModel.Composition);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("abc")]
    [InlineData("2,5")]
    public void AddLine_InvalidQuantity_ShowsExactError(string quantity)
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.NewFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        viewModel.NewQuantityText = quantity;

        viewModel.AddLineCommand.Execute(null);

        Assert.Equal(
            "Количество — целое число больше нуля.",
            viewModel.ValidationSummary);
        Assert.Empty(viewModel.Composition);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
    }

    [Fact]
    public void AddLine_DuplicateFlower_ShowsExactErrorAndKeepsComposition()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "2");

        viewModel.NewFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        viewModel.NewQuantityText = "1";
        viewModel.AddLineCommand.Execute(null);

        Assert.Equal(
            "Цветок «Роза» уже есть в составе — уберите строку и добавьте заново.",
            viewModel.ValidationSummary);
        Assert.Single(viewModel.Composition);
        Assert.Equal(2, viewModel.Composition[0].Quantity);
    }

    [Fact]
    public void RemoveLine_RemovesSelectedAndUpdatesPriceAndSelection()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "2");
        AddLine(viewModel, "Хризантема", "1");
        viewModel.SelectedLine =
            viewModel.Composition.Single(c => c.FlowerName == "Роза");
        Assert.True(viewModel.RemoveLineCommand.CanExecute(null));

        viewModel.RemoveLineCommand.Execute(null);

        Assert.Single(viewModel.Composition);
        Assert.Equal("Хризантема", viewModel.Composition[0].FlowerName);
        Assert.Null(viewModel.SelectedLine);
        Assert.False(viewModel.RemoveLineCommand.CanExecute(null));
        Assert.Equal("80,00 ₽", viewModel.TotalPriceText);
        Assert.Equal(
            "Цветы: 80,00 ₽ · упаковка: — · итог: 80,00 ₽",
            viewModel.PriceSummary);

        viewModel.SelectedLine = viewModel.Composition[0];
        viewModel.RemoveLineCommand.Execute(null);
        Assert.Empty(viewModel.Composition);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
    }

    [Fact]
    public void Price_WithDiscountPackagingAndSeveralLines_UpdatesOnChanges()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "2");
        Assert.Equal(
            "Цветы: 240,00 ₽ · упаковка: — · итог: 240,00 ₽",
            viewModel.PriceSummary);

        AddLine(viewModel, "Хризантема", "1");
        Assert.Equal(
            "Цветы: 320,00 ₽ · упаковка: — · итог: 320,00 ₽",
            viewModel.PriceSummary);

        viewModel.SelectedPackaging =
            viewModel.PackagingOptions.Single(p => p.Id == 1);
        Assert.Equal(
            "Цветы: 320,00 ₽ · упаковка: 120,00 ₽ · итог: 440,00 ₽",
            viewModel.PriceSummary);
        Assert.Equal("440,00 ₽", viewModel.TotalPriceText);

        viewModel.SelectedPackaging = viewModel.PackagingOptions[0];
        Assert.Equal(
            "Цветы: 320,00 ₽ · упаковка: — · итог: 320,00 ₽",
            viewModel.PriceSummary);
        Assert.Equal("320,00 ₽", viewModel.TotalPriceText);
    }

    [Fact]
    public void Price_WhenStockInsufficientAfterReload_ShowsMessagesAndBlocksSave()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "15");
        Assert.Equal("2\u00A0100,00 ₽", viewModel.TotalPriceText);

        _batches.Batches[0].Remaining = 1;
        _batches.Batches[1].Remaining = 1;
        viewModel.Reload();

        Assert.Equal(2, viewModel.FlowerOptions.Single(f => f.Name == "Роза").Available);
        Assert.Equal("Не хватает цветов на остатках — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);

        viewModel.Name = "Из остатков";
        viewModel.SaveCommand.Execute(null);

        Assert.Equal(
            "Не хватает цветов на остатках — измените состав.",
            viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);
    }

    [Fact]
    public void Save_Valid_SavesCustomBouquetAndClearsForm()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "  Весенняя сборка  ";
        viewModel.Note = "  к празднику  ";
        viewModel.SelectedPackaging =
            viewModel.PackagingOptions.Single(p => p.Id == 1);
        AddLine(viewModel, "Роза", "5");
        AddLine(viewModel, "Хризантема", "3");

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(
            "Букет «Весенняя сборка» сохранён в каталоге как «в сборке».",
            viewModel.SuccessMessage);

        Bouquet saved = Assert.Single(_bouquets.Bouquets);
        Assert.Equal("Весенняя сборка", saved.Name);
        Assert.Equal(BouquetKind.Custom, saved.Kind);
        Assert.Null(saved.PriceKopecks);
        Assert.Equal(1, saved.PackagingId);
        Assert.Equal("к празднику", saved.Note);
        Assert.Equal(2, saved.Items.Count);
        Assert.Contains(saved.Items, i => i.FlowerId == 1 && i.Quantity == 5);
        Assert.Contains(saved.Items, i => i.FlowerId == 2 && i.Quantity == 3);

        Assert.Equal(string.Empty, viewModel.Name);
        Assert.Equal(string.Empty, viewModel.Note);
        Assert.Empty(viewModel.Composition);
        Assert.Null(viewModel.SelectedLine);
        Assert.Null(viewModel.SelectedPackaging!.Id);
        Assert.Equal("1", viewModel.NewQuantityText);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
    }

    [Fact]
    public void Save_EmptyName_ShowsExactErrorAndDoesNotSave()
    {
        Seed();
        BuilderViewModel viewModel = Create();

        viewModel.SaveCommand.Execute(null);

        Assert.Equal("Введите название букета.", viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
    }

    [Fact]
    public void Save_DuplicateNameCaseInsensitive_ShowsExactErrorAndDoesNotSave()
    {
        Seed();
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        BuilderViewModel viewModel = Create();
        viewModel.Name = "нежность";

        viewModel.SaveCommand.Execute(null);

        Assert.Equal("Букет «нежность» уже есть в каталоге.", viewModel.ValidationSummary);
        Assert.Single(_bouquets.Bouquets);
    }

    [Fact]
    public void Save_EmptyComposition_ShowsExactErrorAndDoesNotSave()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Новая сборка";

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(
            "Добавьте хотя бы один цветок в состав.",
            viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);
    }

    [Fact]
    public void Clear_ResetsFormSelectionPriceAndMessages()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Сборка";
        AddLine(viewModel, "Роза", "2");
        viewModel.SaveCommand.Execute(null);
        Assert.NotEqual(string.Empty, viewModel.SuccessMessage);

        viewModel.Name = "Ещё";
        viewModel.Note = "заметка";
        AddLine(viewModel, "Хризантема", "1");
        viewModel.SelectedPackaging =
            viewModel.PackagingOptions.Single(p => p.Id == 1);
        viewModel.NewFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        viewModel.NewQuantityText = "0";
        viewModel.AddLineCommand.Execute(null);
        Assert.NotEqual(string.Empty, viewModel.ValidationSummary);

        viewModel.ClearCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.Name);
        Assert.Equal(string.Empty, viewModel.Note);
        Assert.Empty(viewModel.Composition);
        Assert.Null(viewModel.SelectedLine);
        Assert.Null(viewModel.SelectedPackaging!.Id);
        Assert.Equal("1", viewModel.NewQuantityText);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
        Assert.False(viewModel.RemoveLineCommand.CanExecute(null));
    }

    [Fact]
    public void Reload_PreservesSelectionsAndRecalculatesWhenClockMoves()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.SelectedPackaging =
            viewModel.PackagingOptions.Single(p => p.Id == 1);
        AddLine(viewModel, "Роза", "5");
        Assert.Equal(
            "Цветы: 600,00 ₽ · упаковка: 120,00 ₽ · итог: 720,00 ₽",
            viewModel.PriceSummary);

        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        Assert.Equal(2, viewModel.Offers.Count);
        Assert.Equal(10, viewModel.FlowerOptions.Single(f => f.Name == "Роза").Available);
        Assert.NotNull(viewModel.NewFlower);
        Assert.Equal(1, viewModel.NewFlower!.Id);
        Assert.NotNull(viewModel.SelectedPackaging);
        Assert.Equal(1, viewModel.SelectedPackaging!.Id);
        Assert.Equal(
            "Цветы: 750,00 ₽ · упаковка: 120,00 ₽ · итог: 870,00 ₽",
            viewModel.PriceSummary);
        Assert.Equal("870,00 ₽", viewModel.TotalPriceText);
    }

    [Fact]
    public void Reload_SettingsChangeDiscountPercent_UpdatesOffersAndTotal()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "2");
        Assert.Equal("240,00 ₽", viewModel.TotalPriceText);

        _settings.Set(SettingsKeys.DiscountPercent, "50");
        viewModel.Reload();

        BuilderViewModel.StockOfferViewModel discounted = viewModel.Offers[0];
        Assert.Equal("уценка 50%", discounted.StatusText);
        Assert.Equal("75,00 ₽", discounted.PriceText);
        Assert.Equal("150,00 ₽", viewModel.TotalPriceText);
        Assert.Equal(
            "Цветы: 150,00 ₽ · упаковка: — · итог: 150,00 ₽",
            viewModel.PriceSummary);
    }

    [Fact]
    public void Reload_PackagingRemoved_FallsBackToWithoutPackaging()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.SelectedPackaging =
            viewModel.PackagingOptions.Single(p => p.Id == 1);
        AddLine(viewModel, "Роза", "2");
        Assert.Equal("360,00 ₽", viewModel.TotalPriceText);

        _packaging.Packagings.Clear();
        viewModel.Reload();

        Assert.Single(viewModel.PackagingOptions);
        Assert.NotNull(viewModel.SelectedPackaging);
        Assert.Null(viewModel.SelectedPackaging!.Id);
        Assert.Equal("— без упаковки —", viewModel.SelectedPackaging.Name);
        Assert.Equal("240,00 ₽", viewModel.TotalPriceText);
        Assert.Equal(
            "Цветы: 240,00 ₽ · упаковка: — · итог: 240,00 ₽",
            viewModel.PriceSummary);
    }
}
