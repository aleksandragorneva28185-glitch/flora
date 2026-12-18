using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт шага 9 по фиксации суммы заказа: OrdersViewModel пишет
/// TotalKopecks при добавлении/сохранении, не пересчитывает сумму
/// существующих заказов при Reload, отклоняет сборку без остатков;
/// BuilderViewModel фиксирует цену букета в заказе.
/// </summary>
public class OrdersTotalContractTests
{
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeClientRepository _clients = new();
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakePackagingRepository _packaging = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private OrdersViewModel CreateOrders() =>
        new(_orders, _clients, _bouquets, _batches, _flowers, _settings, _clock);

    private BuilderViewModel CreateBuilder() =>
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
        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        _clients.Clients.Add(new Client { Id = 2, Name = "Петров Иван" });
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

        Flower rose = _flowers.Flowers[0];
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1,
            Name = "Нежность",
            Kind = BouquetKind.Ready,
            PriceKopecks = 2_500_00,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 5 } },
        });
        var kraft = _packaging.Packagings[0];
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 2,
            Name = "Сборка",
            Kind = BouquetKind.Custom,
            Packaging = kraft,
            PackagingId = kraft.Id,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 2 } },
        });
    }

    private Order AddOrder(
        long id, long bouquetId, DateOnly readyOn, OrderStatus status, long totalKopecks,
        bool delivery = false, string? address = null, DateOnly? deliveryDate = null,
        long deliveryCost = 0, string? note = null)
    {
        var order = new Order
        {
            Id = id,
            ClientId = 1,
            BouquetId = bouquetId,
            CreatedOn = new DateOnly(2026, 12, 18),
            ReadyOn = readyOn,
            Status = status,
            DeliveryNeeded = delivery,
            Address = address,
            DeliveryDate = deliveryDate,
            DeliveryCostKopecks = deliveryCost,
            TotalKopecks = totalKopecks,
            Note = note,
            Client = _clients.Clients.FirstOrDefault(c => c.Id == 1),
            Bouquet = _bouquets.Bouquets.FirstOrDefault(b => b.Id == bouquetId),
        };
        _orders.Orders.Add(order);
        return order;
    }

    private static void AddBuilderLine(
        BuilderViewModel viewModel, string flowerName, string quantityText)
    {
        viewModel.NewFlower =
            viewModel.FlowerOptions.Single(f => f.Name == flowerName);
        viewModel.NewQuantityText = quantityText;
        viewModel.AddLineCommand.Execute(null);
    }

    [Fact]
    public void OrdersViewModel_Add_ReadyWithoutDelivery_FixesTotalAsBouquetPrice()
    {
        Seed();
        OrdersViewModel viewModel = CreateOrders();
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 1);

        viewModel.AddCommand.Execute(null);

        Order saved = Assert.Single(_orders.Orders);
        Assert.Equal(2_500_00, saved.TotalKopecks);
        Assert.Equal(MoneyText.Format(2_500_00), Assert.Single(viewModel.Orders).TotalText);
    }

    [Fact]
    public void OrdersViewModel_Add_ReadyWithDelivery_FixesTotalWithDelivery()
    {
        Seed();
        OrdersViewModel viewModel = CreateOrders();
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 1);
        viewModel.EditDeliveryNeeded = true;
        viewModel.EditAddress = "ул. Мира, 5";
        viewModel.EditDeliveryDateText = "20.12.2026";
        viewModel.EditDeliveryCostText = "350,00";

        viewModel.AddCommand.Execute(null);

        Order saved = Assert.Single(_orders.Orders);
        Assert.Equal(2_850_00, saved.TotalKopecks);
        Assert.Equal(MoneyText.Format(2_850_00), Assert.Single(viewModel.Orders).TotalText);
    }

    [Fact]
    public void OrdersViewModel_Add_CustomBouquet_FixesTotalFromCurrentStockPrice()
    {
        Seed();
        OrdersViewModel viewModel = CreateOrders();
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 2);

        viewModel.AddCommand.Execute(null);

        Order saved = Assert.Single(_orders.Orders);
        Assert.Equal(360_00, saved.TotalKopecks);
        Assert.Equal(MoneyText.Format(360_00), Assert.Single(viewModel.Orders).TotalText);
    }

    [Fact]
    public void OrdersViewModel_Add_CustomBouquetNotEnoughStock_ShowsExactErrorAndCreatesNothing()
    {
        Seed();
        Flower rose = _flowers.Flowers[0];
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 3,
            Name = "Много роз",
            Kind = BouquetKind.Custom,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 20 } },
        });
        OrdersViewModel viewModel = CreateOrders();
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 3);

        viewModel.AddCommand.Execute(null);

        Assert.Equal(
            "Не хватает цветов на остатках — заказ оформить нельзя.",
            viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
    }

    [Fact]
    public void OrdersViewModel_Reload_KeepsFixedTotal_ButUpdatesOverdueAndBouquetOptions()
    {
        Seed();
        AddOrder(1, 1, new DateOnly(2026, 12, 19), OrderStatus.New, 2_500_00);
        OrdersViewModel viewModel = CreateOrders();
        Assert.Equal(MoneyText.Format(2_500_00), Assert.Single(viewModel.Orders).TotalText);
        Assert.Equal("—", Assert.Single(viewModel.Orders).OverdueText);
        Assert.Equal(2_500_00, viewModel.BouquetOptions.Single(b => b.Id == 1).PriceKopecks);

        _bouquets.Bouquets.Single(b => b.Id == 1).PriceKopecks = 1_999_00;
        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        OrdersViewModel.OrderItemViewModel row = Assert.Single(viewModel.Orders);
        Assert.Equal(MoneyText.Format(2_500_00), row.TotalText);
        Assert.Equal("просрочен", row.OverdueText);
        Assert.Equal(1_999_00, viewModel.BouquetOptions.Single(b => b.Id == 1).PriceKopecks);
    }

    [Fact]
    public void OrdersViewModel_Save_UpdatesFixedTotalKopecks()
    {
        Seed();
        AddOrder(1, 1, new DateOnly(2026, 12, 20), OrderStatus.New, 2_500_00);
        OrdersViewModel viewModel = CreateOrders();
        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);
        viewModel.EditDeliveryNeeded = true;
        viewModel.EditAddress = "ул. Мира, 5";
        viewModel.EditDeliveryDateText = "20.12.2026";
        viewModel.EditDeliveryCostText = "350,00";

        viewModel.SaveChangesCommand.Execute(null);

        Order saved = Assert.Single(_orders.Orders);
        Assert.Equal(2_850_00, saved.TotalKopecks);
        Assert.Equal(MoneyText.Format(2_850_00), Assert.Single(viewModel.Orders).TotalText);
    }

    [Fact]
    public void BuilderViewModel_PlaceOrder_WithPackaging_FixesAssembledPriceInOrder()
    {
        Seed();
        BuilderViewModel viewModel = CreateBuilder();
        viewModel.Name = "Новая сборка";
        viewModel.SelectedPackaging =
            viewModel.PackagingOptions.Single(p => p.Id == 1);
        AddBuilderLine(viewModel, "Роза", "2");
        viewModel.OrderReadyOnText = "20.12.2026";

        viewModel.PlaceOrderCommand.Execute(null);

        Order order = Assert.Single(_orders.Orders);
        Assert.Equal(360_00, order.TotalKopecks);
        Assert.False(order.DeliveryNeeded);
        Assert.Equal(0, order.DeliveryCostKopecks);
    }

    [Fact]
    public void BuilderViewModel_PlaceOrder_WithoutPackaging_FixesFlowersOnlyTotal()
    {
        Seed();
        BuilderViewModel viewModel = CreateBuilder();
        viewModel.Name = "Новая сборка";
        AddBuilderLine(viewModel, "Роза", "2");
        viewModel.OrderReadyOnText = "20.12.2026";

        viewModel.PlaceOrderCommand.Execute(null);

        Order order = Assert.Single(_orders.Orders);
        Assert.Equal(240_00, order.TotalKopecks);
    }
}
