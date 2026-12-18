using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт «Оформить заказ» из конструктора шага 8: создание букета
/// «в сборке» и заказа «новый», все ветки ошибок, очистка формы,
/// сохранение выбранного клиента при Reload.
/// </summary>
public class BuilderOrderContractTests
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
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 5,
            ExpiresOn = new DateOnly(2026, 12, 19),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 25),
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = 2, SupplierId = 1, Quantity = 10, Remaining = 10,
            ExpiresOn = new DateOnly(2026, 12, 25),
        });
    }

    private void AddClients()
    {
        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        _clients.Clients.Add(new Client { Id = 2, Name = "Петров Иван" });
    }

    private static void AddLine(BuilderViewModel viewModel, string flowerName, string quantityText)
    {
        viewModel.NewFlower =
            viewModel.FlowerOptions.Single(f => f.Name == flowerName);
        viewModel.NewQuantityText = quantityText;
        viewModel.AddLineCommand.Execute(null);
    }

    [Fact]
    public void PlaceOrder_Valid_CreatesCustomBouquetAndNewOrderAndClearsForm()
    {
        Seed();
        AddClients();
        BuilderViewModel viewModel = Create();
        Assert.Equal(2, viewModel.ClientOptions.Count);
        Assert.Equal("18.12.2026", viewModel.OrderReadyOnText);
        Assert.Equal("Иванова Анна", viewModel.SelectedClient!.Name);

        viewModel.Name = "  Срочная сборка  ";
        viewModel.Note = "  к празднику  ";
        viewModel.SelectedPackaging =
            viewModel.PackagingOptions.Single(p => p.Id == 1);
        AddLine(viewModel, "Роза", "2");
        viewModel.SelectedClient =
            viewModel.ClientOptions.Single(c => c.Id == 2);
        viewModel.OrderReadyOnText = "20.12.2026";

        viewModel.PlaceOrderCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(
            "Заказ №1 оформлен: букет «Срочная сборка» (в сборке), клиент Петров Иван.",
            viewModel.SuccessMessage);

        Bouquet bouquet = Assert.Single(_bouquets.Bouquets);
        Assert.Equal("Срочная сборка", bouquet.Name);
        Assert.Equal(BouquetKind.Custom, bouquet.Kind);
        Assert.Null(bouquet.PriceKopecks);
        Assert.Equal(1, bouquet.PackagingId);
        Assert.Equal("к празднику", bouquet.Note);
        Assert.Single(bouquet.Items);
        Assert.Contains(bouquet.Items, i => i.FlowerId == 1 && i.Quantity == 2);

        Order order = Assert.Single(_orders.Orders);
        Assert.Equal(2, order.ClientId);
        Assert.Equal(bouquet.Id, order.BouquetId);
        Assert.Equal(new DateOnly(2026, 12, 18), order.CreatedOn);
        Assert.Equal(new DateOnly(2026, 12, 20), order.ReadyOn);
        Assert.Equal(OrderStatus.New, order.Status);
        Assert.False(order.DeliveryNeeded);
        Assert.Null(order.Address);
        Assert.Null(order.DeliveryDate);
        Assert.Equal(0, order.DeliveryCostKopecks);

        Assert.Equal(string.Empty, viewModel.Name);
        Assert.Equal(string.Empty, viewModel.Note);
        Assert.Empty(viewModel.Composition);
        Assert.Null(viewModel.SelectedLine);
        Assert.Null(viewModel.SelectedPackaging!.Id);
        Assert.Equal("1", viewModel.NewQuantityText);
        Assert.Equal("Состав пуст — итог: —", viewModel.PriceSummary);
        Assert.Equal("—", viewModel.TotalPriceText);
        Assert.Equal("18.12.2026", viewModel.OrderReadyOnText);
    }

    [Fact]
    public void PlaceOrder_NoClients_ShowsExactErrorAndCreatesNothing()
    {
        Seed();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Сборка";
        AddLine(viewModel, "Роза", "2");
        Assert.Empty(viewModel.ClientOptions);
        Assert.Null(viewModel.SelectedClient);

        viewModel.PlaceOrderCommand.Execute(null);

        Assert.Equal(
            "В справочнике нет клиентов — добавьте клиента.",
            viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
        Assert.Empty(_bouquets.Bouquets);
    }

    [Fact]
    public void PlaceOrder_NoClientSelected_ShowsExactError()
    {
        Seed();
        AddClients();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Сборка";
        AddLine(viewModel, "Роза", "2");
        viewModel.SelectedClient = null;

        viewModel.PlaceOrderCommand.Execute(null);

        Assert.Equal("Выберите клиента для заказа.", viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
        Assert.Empty(_bouquets.Bouquets);
    }

    [Theory]
    [InlineData("")]
    [InlineData("не дата")]
    [InlineData("2026-12-20")]
    public void PlaceOrder_InvalidReadyOnDate_ShowsExactError(string date)
    {
        Seed();
        AddClients();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Сборка";
        AddLine(viewModel, "Роза", "2");
        viewModel.OrderReadyOnText = date;

        viewModel.PlaceOrderCommand.Execute(null);

        Assert.Equal(
            "Срок готовности — дд.мм.гггг, например 20.12.2026.",
            viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
        Assert.Empty(_bouquets.Bouquets);
    }

    [Fact]
    public void PlaceOrder_ReadyOnBeforeToday_ShowsExactError()
    {
        Seed();
        AddClients();
        BuilderViewModel viewModel = Create();
        viewModel.Name = "Сборка";
        AddLine(viewModel, "Роза", "2");
        viewModel.OrderReadyOnText = "17.12.2026";

        viewModel.PlaceOrderCommand.Execute(null);

        Assert.Equal(
            "Срок готовности не раньше сегодняшнего дня.",
            viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
        Assert.Empty(_bouquets.Bouquets);
    }

    [Fact]
    public void PlaceOrder_ValidatesBouquetNameDuplicateCompositionAndStock()
    {
        Seed();
        AddClients();
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        BuilderViewModel viewModel = Create();
        viewModel.Name = "   ";

        viewModel.PlaceOrderCommand.Execute(null);
        Assert.Equal("Введите название букета.", viewModel.ValidationSummary);

        viewModel.Name = "нежность";
        viewModel.PlaceOrderCommand.Execute(null);
        Assert.Equal("Букет «нежность» уже есть в каталоге.", viewModel.ValidationSummary);

        viewModel.Name = "Новая";
        viewModel.PlaceOrderCommand.Execute(null);
        Assert.Equal(
            "Добавьте хотя бы один цветок в состав.",
            viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
        Assert.Single(_bouquets.Bouquets);

        AddLine(viewModel, "Роза", "15");
        _batches.Batches[0].Remaining = 1;
        _batches.Batches[1].Remaining = 1;
        viewModel.Reload();
        viewModel.PlaceOrderCommand.Execute(null);

        Assert.Equal(
            "Не хватает цветов на остатках — измените состав.",
            viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
        Assert.Single(_bouquets.Bouquets);
    }

    [Fact]
    public void Reload_PreservesSelectedClientById_AndFallsBackWhenRemoved()
    {
        Seed();
        AddClients();
        BuilderViewModel viewModel = Create();
        viewModel.SelectedClient =
            viewModel.ClientOptions.Single(c => c.Id == 2);

        viewModel.Reload();
        Assert.NotNull(viewModel.SelectedClient);
        Assert.Equal(2, viewModel.SelectedClient!.Id);

        _clients.Clients.RemoveAll(c => c.Id == 2);
        viewModel.Reload();

        Assert.Single(viewModel.ClientOptions);
        Assert.NotNull(viewModel.SelectedClient);
        Assert.Equal(1, viewModel.SelectedClient!.Id);
        Assert.Equal("Иванова Анна", viewModel.SelectedClient.Name);
    }
}
