using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Конструктор букета из остатков (ФТ-5): предложения склада с уценкой,
/// лимит количества по суммарному остатку цветка, цена с упаковкой
/// до сохранения, сохранение букета «в сборке».
/// </summary>
public class BuilderViewModelTests
{
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakePackagingRepository _packaging = new();
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeSupplierRepository _suppliers = new();
    private readonly FakeClientRepository _clients = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };
    private readonly FakeDialogService _dialogs = new();

    private BuilderViewModel Create() =>
        new(_flowers, _packaging, _bouquets, _batches, _clients, _orders, _settings, _clock);

    private void Seed()
    {
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        _flowers.Flowers.Add(new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5 });
        _packaging.Packagings.Add(new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 });
        _suppliers.Suppliers.Add(new Supplier { Id = 1, Name = "Теплица № 1" });
        // Сегодня 18.12.2026: партия розы 19.12 — дней 2 → уценка 20 % (120,00);
        // роза 25.12 — свежая 150,00; хризантема 25.12 — свежая 80,00;
        // партия 17.12 — завяла, партия с нулевым остатком — не предлагается.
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
    }

    private static void AddLine(BuilderViewModel viewModel, string flowerName, string quantityText)
    {
        viewModel.NewFlower = viewModel.FlowerOptions.Single(f => f.Name == flowerName);
        viewModel.NewQuantityText = quantityText;
        viewModel.AddLineCommand.Execute(null);
    }

    [Fact]
    public void Constructor_LoadsOffersWithDiscountAndStatus_AndAvailableFlowers()
    {
        Seed();
        BuilderViewModel viewModel = Create();

        Assert.Equal(3, viewModel.Offers.Count);
        BuilderViewModel.StockOfferViewModel discounted = viewModel.Offers[0];
        Assert.Equal("Роза", discounted.FlowerName);
        Assert.Equal("19.12.2026", discounted.ExpiresText);
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal("уценка 20%", discounted.StatusText);
        Assert.Equal(5, discounted.Remaining);
        Assert.Equal("120,00 ₽", discounted.PriceText);

        BuilderViewModel.StockOfferViewModel fresh = viewModel.Offers[1];
        Assert.Equal("Роза", fresh.FlowerName);
        Assert.Equal("25.12.2026", fresh.ExpiresText);
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal("свежий", fresh.StatusText);
        Assert.Equal(10, fresh.Remaining);
        Assert.Equal("150,00 ₽", fresh.PriceText);

        BuilderViewModel.StockOfferViewModel chrys = viewModel.Offers[2];
        Assert.Equal("Хризантема", chrys.FlowerName);
        Assert.Equal("80,00 ₽", chrys.PriceText);

        // Доступно по цветку — сумма остатков его живых партий (5 + 10; завядшая партия не в счёте).
        Assert.Equal(2, viewModel.FlowerOptions.Count);
        Assert.Equal(15, viewModel.FlowerOptions.Single(f => f.Name == "Роза").Available);
        Assert.Equal(10, viewModel.FlowerOptions.Single(f => f.Name == "Хризантема").Available);
        Assert.NotNull(viewModel.NewFlower);
        Assert.Equal("Роза", viewModel.NewFlower!.Name);

        Assert.Equal(2, viewModel.PackagingOptions.Count);
        Assert.Null(viewModel.PackagingOptions[0].Id);
        Assert.Equal("Крафт", viewModel.PackagingOptions[1].Name);
        Assert.Null(viewModel.SelectedPackaging!.Id);

        Assert.Empty(viewModel.Composition);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
        Assert.False(viewModel.RemoveLineCommand.CanExecute(null));
        Assert.True(viewModel.SaveCommand.CanExecute(null));
        Assert.True(viewModel.ClearCommand.CanExecute(null));
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
    }

    [Fact]
    public void AddLine_LimitIsTotalRemainingOfFlower()
    {
        Seed();
        BuilderViewModel viewModel = Create();

        AddLine(viewModel, "Роза", "15");

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Single(viewModel.Composition);
        Assert.Equal(15, viewModel.Composition[0].Quantity);
        Assert.Equal("1", viewModel.NewQuantityText);
        Assert.Equal("2\u00A0100,00 ₽", viewModel.TotalPriceText); // 5 × 120 + 10 × 150

        BuilderViewModel second = Create();
        AddLine(second, "Роза", "16");

        Assert.Equal("Нельзя больше остатка: доступно 15 шт. «Роза».", second.ValidationSummary);
        Assert.Empty(second.Composition);
        Assert.Equal("Состав пуст — итог: —", second.PriceSummary);
    }

    [Fact]
    public void AddLine_Validation_NoFlowerInvalidQuantityDuplicate()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.NewFlower = null;

        viewModel.AddLineCommand.Execute(null);
        Assert.Equal("Выберите цветок.", viewModel.ValidationSummary);

        viewModel.NewFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        foreach (string bad in new[] { "", "0", "-3", "abc", "2,5" })
        {
            viewModel.NewQuantityText = bad;
            viewModel.AddLineCommand.Execute(null);
            Assert.Equal("Количество — целое число больше нуля.", viewModel.ValidationSummary);
            Assert.Empty(viewModel.Composition);
        }

        viewModel.NewQuantityText = "2";
        viewModel.AddLineCommand.Execute(null);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(2, Assert.Single(viewModel.Composition).Quantity);
        Assert.NotNull(viewModel.SelectedLine);
        Assert.True(viewModel.RemoveLineCommand.CanExecute(null));

        viewModel.NewFlower = viewModel.FlowerOptions.Single(f => f.Name == "Роза");
        viewModel.NewQuantityText = "1";
        viewModel.AddLineCommand.Execute(null);
        Assert.Equal(
            "Цветок «Роза» уже есть в составе — уберите строку и добавьте заново.",
            viewModel.ValidationSummary);
        Assert.Single(viewModel.Composition);
    }

    [Fact]
    public void Constructor_NoStock_OffersEmptyAndNoFlowerOptions()
    {
        Seed();
        _batches.Batches.Clear();

        BuilderViewModel viewModel = Create();

        Assert.Empty(viewModel.Offers);
        Assert.Empty(viewModel.FlowerOptions);
        Assert.Null(viewModel.NewFlower);
        viewModel.AddLineCommand.Execute(null);
        Assert.Equal("Выберите цветок.", viewModel.ValidationSummary);
    }

    [Fact]
    public void Price_ComputedWithDiscountAndPackaging_AndUpdatedOnChanges()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "2");
        // 2 × 120,00 (уценённая партия первой)
        Assert.Equal("Цветы: 240,00 ₽ · упаковка: — · итог: 240,00 ₽", viewModel.PriceSummary);
        Assert.Equal("240,00 ₽", viewModel.TotalPriceText);

        AddLine(viewModel, "Хризантема", "1");
        Assert.Equal("Цветы: 320,00 ₽ · упаковка: — · итог: 320,00 ₽", viewModel.PriceSummary);

        viewModel.SelectedPackaging = viewModel.PackagingOptions.Single(p => p.Id == 1);
        Assert.Equal("Цветы: 320,00 ₽ · упаковка: 120,00 ₽ · итог: 440,00 ₽", viewModel.PriceSummary);
        Assert.Equal("440,00 ₽", viewModel.TotalPriceText);

        // Убираем розу — хризантема 80,00 + упаковка 120,00
        viewModel.SelectedLine = viewModel.Composition.Single(c => c.FlowerName == "Роза");
        viewModel.RemoveLineCommand.Execute(null);
        Assert.Equal("Цветы: 80,00 ₽ · упаковка: 120,00 ₽ · итог: 200,00 ₽", viewModel.PriceSummary);
        Assert.Equal("200,00 ₽", viewModel.TotalPriceText);
    }

    [Fact]
    public void Save_Valid_SavesCustomBouquetWithNullPrice_AndClearsForm()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "  Весенняя сборка  ";
        viewModel.Note = "  к празднику  ";
        viewModel.SelectedPackaging = viewModel.PackagingOptions.Single(p => p.Id == 1);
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
        Assert.Null(viewModel.SelectedPackaging!.Id);
        Assert.Equal("1", viewModel.NewQuantityText);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
    }

    [Fact]
    public void Save_Validation_EmptyNameDuplicateEmptyComposition()
    {
        Seed();
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        BuilderViewModel viewModel = Create();

        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Введите название букета.", viewModel.ValidationSummary);

        viewModel.Name = "нежность";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Букет «нежность» уже есть в каталоге.", viewModel.ValidationSummary);

        viewModel.Name = "Новая сборка";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Добавьте хотя бы один цветок в состав.", viewModel.ValidationSummary);
        Assert.Single(_bouquets.Bouquets);
    }

    [Fact]
    public void Save_StockRanOutAfterReload_ShowsErrorAndDoesNotSave()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "15");
        Assert.Equal("2\u00A0100,00 ₽", viewModel.TotalPriceText);

        // Остатки уменьшились (списание): 5 → 1 и 10 → 1, доступно 2.
        _batches.Batches[0].Remaining = 1;
        _batches.Batches[1].Remaining = 1;
        viewModel.Reload();

        Assert.Equal("Не хватает цветов на остатках — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);

        viewModel.Name = "Из остатков";
        viewModel.SaveCommand.Execute(null);

        Assert.Equal("Не хватает цветов на остатках — измените состав.", viewModel.ValidationSummary);
        Assert.Empty(_bouquets.Bouquets);
    }

    [Fact]
    public void Clear_ResetsFormAndMessages()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Сборка";
        viewModel.Note = "заметка";
        AddLine(viewModel, "Роза", "2");
        viewModel.SelectedPackaging = viewModel.PackagingOptions.Single(p => p.Id == 1);
        viewModel.SaveCommand.Execute(null);
        Assert.NotEqual(string.Empty, viewModel.SuccessMessage);

        viewModel.Name = "Ещё";
        AddLine(viewModel, "Хризантема", "1");
        viewModel.ClearCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.Name);
        Assert.Equal(string.Empty, viewModel.Note);
        Assert.Empty(viewModel.Composition);
        Assert.Null(viewModel.SelectedPackaging!.Id);
        Assert.Equal("1", viewModel.NewQuantityText);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
    }

    [Fact]
    public void Reload_RecalculatesOffersAndPrice_WhenClockMoves()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        AddLine(viewModel, "Роза", "5");
        Assert.Equal("600,00 ₽", viewModel.TotalPriceText); // 5 × 120,00 (уценённая партия)

        // 20.12: партия 19.12 завяла; остаётся свежая 150,00 → 5 × 150,00
        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        Assert.Equal(2, viewModel.Offers.Count);
        Assert.Equal(10, viewModel.FlowerOptions.Single(f => f.Name == "Роза").Available);
        Assert.Equal("750,00 ₽", viewModel.TotalPriceText);
        Assert.Equal("Цветы: 750,00 ₽ · упаковка: — · итог: 750,00 ₽", viewModel.PriceSummary);
    }

    [Fact]
    public void MainViewModel_ShowBuilderCommand_CallsDialogAndReloadsCatalog()
    {
        Seed();
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            Items = { new BouquetItem { FlowerId = 1, Quantity = 2 } },
        });
        var main = new MainViewModel(_bouquets, _batches, _flowers, _settings, _clock, _dialogs);
        Assert.Equal("240,00 ₽", Assert.Single(main.Bouquets).PriceText);

        main.ShowBuilderCommand.Execute(null);

        Assert.Equal(1, _dialogs.BuilderShown);

        // Диалог конструктора добавил букет — после закрытия главное окно перечитало каталог.
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 2,
            Name = "Новая",
            Kind = BouquetKind.Custom,
            Items = { new BouquetItem { FlowerId = 2, Quantity = 1 } },
        });
        main.ShowBuilderCommand.Execute(null);
        Assert.Equal(2, _dialogs.BuilderShown);
        Assert.Equal(2, main.Bouquets.Count);
        Assert.Equal("Букетов: 2, партий с остатком: 4", main.StatusText);
    }

    [Fact]
    public void PlaceOrder_Valid_SavesCustomBouquetAndNewOrderForClient()
    {
        Seed();
        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Срочная сборка";
        AddLine(viewModel, "Роза", "2");
        viewModel.SelectedClient = viewModel.ClientOptions.Single(c => c.Id == 1);
        viewModel.OrderReadyOnText = "20.12.2026";

        viewModel.PlaceOrderCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(
            "Заказ №1 оформлен: букет «Срочная сборка» (в сборке), клиент Иванова Анна.",
            viewModel.SuccessMessage);

        Bouquet bouquet = Assert.Single(_bouquets.Bouquets);
        Assert.Equal("Срочная сборка", bouquet.Name);
        Assert.Equal(BouquetKind.Custom, bouquet.Kind);
        Assert.Null(bouquet.PriceKopecks);
        Assert.Single(bouquet.Items);

        Order order = Assert.Single(_orders.Orders);
        Assert.Equal(1, order.ClientId);
        Assert.Equal(bouquet.Id, order.BouquetId);
        Assert.Equal(new DateOnly(2026, 12, 18), order.CreatedOn);
        Assert.Equal(new DateOnly(2026, 12, 20), order.ReadyOn);
        Assert.Equal(OrderStatus.New, order.Status);
        Assert.False(order.DeliveryNeeded);
        Assert.Equal(0, order.DeliveryCostKopecks);
        // 2 розы: 19.12 уценена 20 % (2 × 120,00 = 240,00); упаковка не выбрана.
        Assert.Equal(240_00, order.TotalKopecks);

        Assert.Equal(string.Empty, viewModel.Name);
        Assert.Empty(viewModel.Composition);
        Assert.Equal("18.12.2026", viewModel.OrderReadyOnText);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
    }

    [Fact]
    public void PlaceOrder_Validation_ClientMissing_ReadyDate()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Сборка";
        AddLine(viewModel, "Роза", "2");

        // Клиентов нет.
        viewModel.PlaceOrderCommand.Execute(null);
        Assert.Equal("В справочнике нет клиентов — добавьте клиента.", viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);

        // Клиент есть, но срок неверный.
        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        viewModel.Reload();
        viewModel.SelectedClient = null;
        viewModel.PlaceOrderCommand.Execute(null);
        Assert.Equal("Выберите клиента для заказа.", viewModel.ValidationSummary);

        viewModel.SelectedClient = viewModel.ClientOptions[0];
        viewModel.OrderReadyOnText = "не дата";
        viewModel.PlaceOrderCommand.Execute(null);
        Assert.Equal("Срок готовности — дд.мм.гггг, например 20.12.2026.", viewModel.ValidationSummary);

        viewModel.OrderReadyOnText = "17.12.2026";
        viewModel.PlaceOrderCommand.Execute(null);
        Assert.Equal("Срок готовности не раньше сегодняшнего дня.", viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
        Assert.Empty(_bouquets.Bouquets);

        // Ошибки букета срабатывают и при заказе.
        viewModel.OrderReadyOnText = "20.12.2026";
        viewModel.Name = "   ";
        viewModel.PlaceOrderCommand.Execute(null);
        Assert.Equal("Введите название букета.", viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
    }
}
