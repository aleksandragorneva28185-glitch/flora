using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт OrdersViewModel шага 8: список заказов, опции и подсказка
/// цены, все ветки валидации, добавление/сохранение, доступность команд
/// по статусам, цепочка и отмена, отказ ChangeStatus, Reload по IClock.
/// </summary>
public class OrdersViewModelContractTests
{
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeClientRepository _clients = new();
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private OrdersViewModel Create() =>
        new(_orders, _clients, _bouquets, _batches, _flowers, _settings, _clock);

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
        var kraft = new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 };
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
        long id,
        long clientId,
        long bouquetId,
        DateOnly readyOn,
        OrderStatus status = OrderStatus.New,
        bool delivery = false,
        string? address = null,
        DateOnly? deliveryDate = null,
        long deliveryCost = 0,
        string? note = null,
        DateOnly? createdOn = null)
    {
        long basePrice = bouquetId == 1 ? 2_500_00 : 360_00;
        var order = new Order
        {
            Id = id,
            ClientId = clientId,
            BouquetId = bouquetId,
            CreatedOn = createdOn ?? new DateOnly(2026, 12, 18),
            ReadyOn = readyOn,
            Status = status,
            DeliveryNeeded = delivery,
            Address = address,
            DeliveryDate = deliveryDate,
            DeliveryCostKopecks = deliveryCost,
            TotalKopecks = basePrice + (delivery ? deliveryCost : 0),
            Note = note,
            Client = _clients.Clients.FirstOrDefault(c => c.Id == clientId),
            Bouquet = _bouquets.Bouquets.FirstOrDefault(b => b.Id == bouquetId),
        };
        _orders.Orders.Add(order);
        return order;
    }

    [Fact]
    public void Constructor_LoadsOrdersWithNamesStatusDeliveryTotalAndOverdue()
    {
        Seed();
        AddOrder(
            1, 1, 1, new DateOnly(2026, 12, 20),
            delivery: true, address: "ул. Ленина, 12",
            deliveryDate: new DateOnly(2026, 12, 20), deliveryCost: 350_00);
        AddOrder(2, 2, 2, new DateOnly(2026, 12, 17), OrderStatus.InProgress);
        AddOrder(3, 1, 1, new DateOnly(2026, 12, 10), OrderStatus.Ready);
        AddOrder(4, 1, 1, new DateOnly(2026, 12, 10), OrderStatus.Delivered);
        AddOrder(5, 1, 1, new DateOnly(2026, 12, 10), OrderStatus.Cancelled);

        OrdersViewModel viewModel = Create();

        OrdersViewModel.OrderItemViewModel first = viewModel.Orders.Single(o => o.Id == 1);
        Assert.Equal("Иванова Анна", first.ClientName);
        Assert.Equal("Нежность", first.BouquetName);
        Assert.Equal("18.12.2026", first.CreatedText);
        Assert.Equal("20.12.2026", first.ReadyText);
        Assert.Equal(OrderStatus.New, first.Status);
        Assert.Equal("новый", first.StatusText);
        Assert.Equal("ул. Ленина, 12, 20.12.2026, 350,00 ₽", first.DeliveryText);
        Assert.Equal("2\u00A0850,00 ₽", first.TotalText);
        Assert.Equal("—", first.OverdueText);

        OrdersViewModel.OrderItemViewModel overdue = viewModel.Orders.Single(o => o.Id == 2);
        Assert.Equal("Петров Иван", overdue.ClientName);
        Assert.Equal("Сборка", overdue.BouquetName);
        Assert.Equal("в сборке", overdue.StatusText);
        Assert.Equal("—", overdue.DeliveryText);
        Assert.Equal("360,00 ₽", overdue.TotalText);
        Assert.Equal("просрочен", overdue.OverdueText);

        Assert.Equal("готов", viewModel.Orders.Single(o => o.Id == 3).StatusText);
        Assert.Equal("—", viewModel.Orders.Single(o => o.Id == 3).OverdueText);
        Assert.Equal("доставлен", viewModel.Orders.Single(o => o.Id == 4).StatusText);
        Assert.Equal("отменён", viewModel.Orders.Single(o => o.Id == 5).StatusText);
        Assert.Equal("—", viewModel.Orders.Single(o => o.Id == 5).OverdueText);

        Assert.Equal(2, viewModel.ClientOptions.Count);
        Assert.Equal(2, viewModel.BouquetOptions.Count);
        OrdersViewModel.BouquetOption ready =
            viewModel.BouquetOptions.Single(b => b.Name == "Нежность");
        Assert.False(ready.IsCustom);
        Assert.Equal(2_500_00, ready.PriceKopecks);
        OrdersViewModel.BouquetOption custom =
            viewModel.BouquetOptions.Single(b => b.Name == "Сборка");
        Assert.True(custom.IsCustom);
        Assert.Equal(360_00, custom.PriceKopecks);

        Assert.Equal(1, viewModel.EditClient!.Id);
        Assert.Equal(1, viewModel.EditBouquet!.Id);
        Assert.Equal("18.12.2026", viewModel.EditCreatedOnText);
        Assert.Equal("18.12.2026", viewModel.EditReadyOnText);
        Assert.False(viewModel.EditDeliveryNeeded);
        Assert.Equal(
            "Букет: 2\u00A0500,00 ₽ · доставка не нужна",
            viewModel.PriceHint);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
    }

    [Fact]
    public void Constructor_EmptyStorage_DefaultsAndNoSelection()
    {
        OrdersViewModel viewModel = Create();

        Assert.Empty(viewModel.Orders);
        Assert.Empty(viewModel.ClientOptions);
        Assert.Empty(viewModel.BouquetOptions);
        Assert.Null(viewModel.EditClient);
        Assert.Null(viewModel.EditBouquet);
        Assert.Equal("18.12.2026", viewModel.EditCreatedOnText);
        Assert.Equal("18.12.2026", viewModel.EditReadyOnText);
        Assert.Equal("Выберите букет.", viewModel.PriceHint);
        Assert.True(viewModel.AddCommand.CanExecute(null));
        Assert.True(viewModel.NewCommand.CanExecute(null));
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
    }

    [Fact]
    public void PriceHint_ReadyCustomDeliveryAndInvalidCost()
    {
        Seed();
        OrdersViewModel viewModel = Create();

        Assert.Equal(
            "Букет: 2\u00A0500,00 ₽ · доставка не нужна",
            viewModel.PriceHint);

        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 2);
        Assert.Equal("Букет: 360,00 ₽ · доставка не нужна", viewModel.PriceHint);

        viewModel.EditDeliveryNeeded = true;
        Assert.Equal("Стоимость доставки — число рублей.", viewModel.PriceHint);

        viewModel.EditDeliveryCostText = "350,00";
        Assert.Equal(
            "Букет: 360,00 ₽ + доставка: 350,00 ₽ = 710,00 ₽",
            viewModel.PriceHint);

        viewModel.EditDeliveryCostText = "abc";
        Assert.Equal("Стоимость доставки — число рублей.", viewModel.PriceHint);
    }

    [Fact]
    public void PriceHint_NoBouquetOrInsufficientStock_ShowsExactMessages()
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
        OrdersViewModel viewModel = Create();

        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 3);
        Assert.Equal(
            "Цена букета: — (не хватает цветов на остатках).",
            viewModel.PriceHint);

        viewModel.EditBouquet = null;
        Assert.Equal("Выберите букет.", viewModel.PriceHint);
    }

    [Fact]
    public void Add_ValidWithoutDelivery_SavesOrderAndResetsForm()
    {
        Seed();
        OrdersViewModel viewModel = Create();
        viewModel.EditClient = viewModel.ClientOptions.Single(c => c.Id == 2);
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 2);
        viewModel.EditReadyOnText = "20.12.2026";
        viewModel.EditNote = "  к 20-му  ";
        viewModel.EditAddress = "ул. Мира, 5";
        viewModel.EditDeliveryDateText = "20.12.2026";
        viewModel.EditDeliveryCostText = "350,00";

        viewModel.AddCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal("Заказ №1 добавлен.", viewModel.SuccessMessage);
        Order saved = Assert.Single(_orders.Orders);
        Assert.Equal(2, saved.ClientId);
        Assert.Equal(2, saved.BouquetId);
        Assert.Equal(new DateOnly(2026, 12, 18), saved.CreatedOn);
        Assert.Equal(new DateOnly(2026, 12, 20), saved.ReadyOn);
        Assert.Equal(OrderStatus.New, saved.Status);
        Assert.False(saved.DeliveryNeeded);
        Assert.Null(saved.Address);
        Assert.Null(saved.DeliveryDate);
        Assert.Equal(0, saved.DeliveryCostKopecks);
        Assert.Equal("к 20-му", saved.Note);

        Assert.Null(viewModel.SelectedOrder);
        Assert.Equal(1, viewModel.EditClient!.Id);
        Assert.Equal(1, viewModel.EditBouquet!.Id);
        Assert.Equal("18.12.2026", viewModel.EditCreatedOnText);
        Assert.Equal("18.12.2026", viewModel.EditReadyOnText);
        Assert.False(viewModel.EditDeliveryNeeded);
        Assert.Equal(string.Empty, viewModel.EditAddress);
        Assert.Equal(string.Empty, viewModel.EditDeliveryDateText);
        Assert.Equal(string.Empty, viewModel.EditDeliveryCostText);
        Assert.Equal(string.Empty, viewModel.EditNote);

        OrdersViewModel.OrderItemViewModel row = Assert.Single(viewModel.Orders);
        Assert.Equal("Петров Иван", row.ClientName);
        Assert.Equal("Сборка", row.BouquetName);
        Assert.Equal("новый", row.StatusText);
        Assert.Equal("360,00 ₽", row.TotalText);
    }

    [Fact]
    public void Add_ValidWithDelivery_StoresDeliveryAndIncludesItInTotal()
    {
        Seed();
        OrdersViewModel viewModel = Create();
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 1);
        viewModel.EditReadyOnText = "20.12.2026";
        viewModel.EditDeliveryNeeded = true;
        viewModel.EditAddress = "  ул. Мира, 5  ";
        viewModel.EditDeliveryDateText = "20.12.2026";
        viewModel.EditDeliveryCostText = "350,00";

        viewModel.AddCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Order saved = Assert.Single(_orders.Orders);
        Assert.True(saved.DeliveryNeeded);
        Assert.Equal("ул. Мира, 5", saved.Address);
        Assert.Equal(new DateOnly(2026, 12, 20), saved.DeliveryDate);
        Assert.Equal(350_00, saved.DeliveryCostKopecks);

        OrdersViewModel.OrderItemViewModel row = Assert.Single(viewModel.Orders);
        Assert.Equal("ул. Мира, 5, 20.12.2026, 350,00 ₽", row.DeliveryText);
        Assert.Equal("2\u00A0850,00 ₽", row.TotalText);
    }

    [Fact]
    public void Add_Validation_NoClientsNoBouquetsAndNoSelection()
    {
        OrdersViewModel viewModel = Create();

        viewModel.AddCommand.Execute(null);
        Assert.Equal(
            "В справочнике нет клиентов — добавьте клиента.",
            viewModel.ValidationSummary);

        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        viewModel.Reload();
        viewModel.AddCommand.Execute(null);
        Assert.Equal(
            "В каталоге нет букетов — добавьте букет.",
            viewModel.ValidationSummary);

        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        viewModel.Reload();
        viewModel.EditClient = null;
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Выберите клиента.", viewModel.ValidationSummary);

        viewModel.EditClient = viewModel.ClientOptions[0];
        viewModel.EditBouquet = null;
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Выберите букет.", viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
    }

    [Fact]
    public void Add_Validation_DatesReadinessAndDeliveryBranches()
    {
        Seed();
        OrdersViewModel viewModel = Create();

        viewModel.EditCreatedOnText = string.Empty;
        viewModel.AddCommand.Execute(null);
        Assert.Equal(
            "Дата создания — дд.мм.гггг, например 18.12.2026.",
            viewModel.ValidationSummary);

        viewModel.EditCreatedOnText = "18.12.2026";
        viewModel.EditReadyOnText = "32.12.2026";
        viewModel.AddCommand.Execute(null);
        Assert.Equal(
            "Срок готовности — дд.мм.гггг, например 20.12.2026.",
            viewModel.ValidationSummary);

        viewModel.EditReadyOnText = "17.12.2026";
        viewModel.AddCommand.Execute(null);
        Assert.Equal(
            "Срок готовности не раньше даты создания.",
            viewModel.ValidationSummary);

        viewModel.EditReadyOnText = "20.12.2026";
        viewModel.EditDeliveryNeeded = true;
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Укажите адрес доставки.", viewModel.ValidationSummary);

        viewModel.EditAddress = "ул. Мира, 5";
        viewModel.AddCommand.Execute(null);
        Assert.Equal(
            "Дата доставки — дд.мм.гггг, например 20.12.2026.",
            viewModel.ValidationSummary);

        viewModel.EditDeliveryDateText = "20.12.2026";
        foreach (string badCost in new[] { string.Empty, "дорого", "-5" })
        {
            viewModel.EditDeliveryCostText = badCost;
            viewModel.AddCommand.Execute(null);
            Assert.Equal(
                "Стоимость доставки — число рублей, например 350,00.",
                viewModel.ValidationSummary);
        }

        Assert.Empty(_orders.Orders);
    }

    [Fact]
    public void SelectingOrder_LoadsFormAndSaveUpdatesKeepingSelection()
    {
        Seed();
        AddOrder(
            1, 1, 1, new DateOnly(2026, 12, 20),
            delivery: true, address: "ул. Ленина, 12",
            deliveryDate: new DateOnly(2026, 12, 20),
            deliveryCost: 350_00, note: "с запиской");
        OrdersViewModel viewModel = Create();

        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);

        Assert.True(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.True(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.False(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));
        Assert.Equal(1, viewModel.EditClient!.Id);
        Assert.Equal(1, viewModel.EditBouquet!.Id);
        Assert.Equal("18.12.2026", viewModel.EditCreatedOnText);
        Assert.Equal("20.12.2026", viewModel.EditReadyOnText);
        Assert.True(viewModel.EditDeliveryNeeded);
        Assert.Equal("ул. Ленина, 12", viewModel.EditAddress);
        Assert.Equal("20.12.2026", viewModel.EditDeliveryDateText);
        Assert.Equal("350,00", viewModel.EditDeliveryCostText);
        Assert.Equal("с запиской", viewModel.EditNote);

        viewModel.EditReadyOnText = "21.12.2026";
        viewModel.EditAddress = "ул. Мира, 5";
        viewModel.EditDeliveryCostText = "400,00";
        viewModel.SaveChangesCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal("Заказ №1 сохранён.", viewModel.SuccessMessage);
        Order saved = Assert.Single(_orders.Orders);
        Assert.Equal(new DateOnly(2026, 12, 21), saved.ReadyOn);
        Assert.Equal("ул. Мира, 5", saved.Address);
        Assert.Equal(400_00, saved.DeliveryCostKopecks);
        Assert.NotNull(viewModel.SelectedOrder);
        Assert.Equal(1, viewModel.SelectedOrder!.Id);
        Assert.Equal("2\u00A0900,00 ₽", Assert.Single(viewModel.Orders).TotalText);
    }

    [Fact]
    public void StatusCommands_CanExecuteMatrix_ForEveryStatus()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.New);
        AddOrder(2, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.InProgress);
        AddOrder(3, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.Ready);
        AddOrder(4, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.Delivered);
        AddOrder(5, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.Cancelled);
        OrdersViewModel viewModel = Create();
        Assert.True(viewModel.AddCommand.CanExecute(null));
        Assert.True(viewModel.NewCommand.CanExecute(null));

        void Select(long id) =>
            viewModel.SelectedOrder = viewModel.Orders.Single(o => o.Id == id);

        Select(1);
        Assert.True(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.True(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.False(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));

        Select(2);
        Assert.True(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.True(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.False(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));

        Select(3);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.True(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));

        Select(4);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.False(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));

        Select(5);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.False(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
    }

    [Fact]
    public void ChangeStatus_ChainInProgressReadyDelivered_UpdatesStatusAndSelection()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20));
        OrdersViewModel viewModel = Create();
        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);

        viewModel.MarkInProgressCommand.Execute(null);
        Assert.Equal(OrderStatus.InProgress, _orders.Orders[0].Status);
        Assert.Equal("Заказ №1: статус «в сборке».", viewModel.SuccessMessage);
        Assert.Equal("в сборке", Assert.Single(viewModel.Orders).StatusText);
        Assert.Equal(1, viewModel.SelectedOrder!.Id);
        Assert.True(viewModel.MarkReadyCommand.CanExecute(null));

        viewModel.MarkReadyCommand.Execute(null);
        Assert.Equal(OrderStatus.Ready, _orders.Orders[0].Status);
        Assert.Equal("Заказ №1: статус «готов».", viewModel.SuccessMessage);
        Assert.Equal("готов", Assert.Single(viewModel.Orders).StatusText);
        Assert.True(viewModel.MarkDeliveredCommand.CanExecute(null));

        viewModel.MarkDeliveredCommand.Execute(null);
        Assert.Equal(OrderStatus.Delivered, _orders.Orders[0].Status);
        Assert.Equal("Заказ №1: статус «доставлен».", viewModel.SuccessMessage);
        Assert.Equal("доставлен", Assert.Single(viewModel.Orders).StatusText);
        Assert.Equal(1, viewModel.SelectedOrder!.Id);
        Assert.False(viewModel.CancelCommand.CanExecute(null));
    }

    [Fact]
    public void Cancel_FromReady_SetsCancelledStatusAndMessage()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.Ready);
        OrdersViewModel viewModel = Create();
        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);
        Assert.True(viewModel.CancelCommand.CanExecute(null));

        viewModel.CancelCommand.Execute(null);

        Assert.Equal(OrderStatus.Cancelled, _orders.Orders[0].Status);
        Assert.Equal("Заказ №1: статус «отменён».", viewModel.SuccessMessage);
        Assert.Equal("отменён", Assert.Single(viewModel.Orders).StatusText);
        Assert.Equal(1, viewModel.SelectedOrder!.Id);
        Assert.False(viewModel.CancelCommand.CanExecute(null));
    }

    [Fact]
    public void ChangeStatusError_ShowsValidationClearsSuccessAndKeepsState()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.InProgress);
        OrdersViewModel viewModel = Create();
        viewModel.AddCommand.Execute(null); // успешное действие ставит SuccessMessage
        Assert.NotEqual(string.Empty, viewModel.SuccessMessage);

        viewModel.SelectedOrder = viewModel.Orders.Single(o => o.Id == 1);
        const string error = "Не хватает остатка цветка «Роза»: нужно 20, доступно 15.";
        _orders.ChangeStatusError = error;

        viewModel.MarkReadyCommand.Execute(null);

        Assert.Equal(error, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
        Assert.Equal(OrderStatus.InProgress, _orders.Orders.Single(o => o.Id == 1).Status);
        Assert.Equal("в сборке", viewModel.Orders.Single(o => o.Id == 1).StatusText);
        Assert.Equal(1, viewModel.SelectedOrder!.Id);
    }

    [Fact]
    public void Reload_OverdueChanges_WhenClockMoves_AndOrderTotalStaysFixed()
    {
        Seed();
        AddOrder(2, 2, 2, new DateOnly(2026, 12, 19), OrderStatus.New);
        OrdersViewModel viewModel = Create();
        Assert.Equal("360,00 ₽", Assert.Single(viewModel.Orders).TotalText);
        Assert.Equal("—", Assert.Single(viewModel.Orders).OverdueText);

        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        OrdersViewModel.OrderItemViewModel row = Assert.Single(viewModel.Orders);
        // Сумма заказа зафиксирована при оформлении и не пересчитывается.
        Assert.Equal("360,00 ₽", row.TotalText);
        Assert.Equal("просрочен", row.OverdueText);
        // Актуальная цена сборки в опциях букетов — по новым остаткам (420,00).
        Assert.Equal(420_00, viewModel.BouquetOptions.Single(b => b.Id == 2).PriceKopecks);
    }

    [Fact]
    public void NewCommand_ResetsSelectionAndForm()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20));
        OrdersViewModel viewModel = Create();
        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);
        viewModel.EditAddress = "что-то";
        viewModel.EditNote = "заметка";
        viewModel.EditDeliveryNeeded = true;

        viewModel.NewCommand.Execute(null);

        Assert.Null(viewModel.SelectedOrder);
        Assert.Equal(1, viewModel.EditClient!.Id);
        Assert.Equal(1, viewModel.EditBouquet!.Id);
        Assert.Equal("18.12.2026", viewModel.EditCreatedOnText);
        Assert.Equal("18.12.2026", viewModel.EditReadyOnText);
        Assert.False(viewModel.EditDeliveryNeeded);
        Assert.Equal(string.Empty, viewModel.EditAddress);
        Assert.Equal(string.Empty, viewModel.EditDeliveryDateText);
        Assert.Equal(string.Empty, viewModel.EditDeliveryCostText);
        Assert.Equal(string.Empty, viewModel.EditNote);
        Assert.Equal(
            "Букет: 2\u00A0500,00 ₽ · доставка не нужна",
            viewModel.PriceHint);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
    }
}
