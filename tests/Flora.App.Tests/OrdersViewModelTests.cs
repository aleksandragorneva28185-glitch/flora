using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Окно заказов (ФТ-6): список с суммой и просрочкой, добавление,
/// редактирование, цепочка статусов, отказ перехода с сообщением,
/// доставка в сумме заказа, пересчёт при смене даты.
/// </summary>
public class OrdersViewModelTests
{
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeClientRepository _clients = new();
    private readonly FakeBouquetRepository _bouquets = new();
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakePackagingRepository _packaging = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private OrdersViewModel Create() =>
        new(_orders, _clients, _bouquets, _batches, _flowers, _settings, _clock);

    private void Seed()
    {
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        _flowers.Flowers.Add(new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5 });
        _packaging.Packagings.Add(new Packaging { Id = 1, Name = "Крафт", PriceKopecks = 120_00 });
        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        _clients.Clients.Add(new Client { Id = 2, Name = "Петров Иван" });
        // 18.12.2026: роза 19.12 — уценка 20 % (120,00); роза 25.12 — 150,00; хриз 25.12 — 80,00.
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

        var rose = _flowers.Flowers[0];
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
        long id,
        long clientId,
        long bouquetId,
        DateOnly readyOn,
        OrderStatus status = OrderStatus.New,
        bool delivery = false,
        string? address = null,
        DateOnly? deliveryDate = null,
        long deliveryCost = 0,
        string? note = null)
    {
        long basePrice = bouquetId == 1 ? 2_500_00 : 360_00;
        var order = new Order
        {
            Id = id,
            ClientId = clientId,
            BouquetId = bouquetId,
            CreatedOn = new DateOnly(2026, 12, 18),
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
            delivery: true, address: "ул. Ленина, 12", deliveryDate: new DateOnly(2026, 12, 20),
            deliveryCost: 350_00);
        AddOrder(2, 2, 2, new DateOnly(2026, 12, 17), OrderStatus.InProgress); // просрочен
        AddOrder(3, 1, 1, new DateOnly(2026, 12, 10), OrderStatus.Delivered);
        AddOrder(4, 1, 1, new DateOnly(2026, 12, 10), OrderStatus.Cancelled);
        AddOrder(5, 1, 1, new DateOnly(2026, 12, 15), OrderStatus.Ready);

        OrdersViewModel viewModel = Create();

        OrdersViewModel.OrderItemViewModel first = viewModel.Orders.Single(o => o.Id == 1);
        Assert.Equal("Иванова Анна", first.ClientName);
        Assert.Equal("Нежность", first.BouquetName);
        Assert.Equal("18.12.2026", first.CreatedText);
        Assert.Equal("20.12.2026", first.ReadyText);
        Assert.Equal("новый", first.StatusText);
        Assert.Equal("ул. Ленина, 12, 20.12.2026, 350,00 ₽", first.DeliveryText);
        Assert.Equal(MoneyText.Format(2_850_00), first.TotalText);
        Assert.Equal("—", first.OverdueText);

        OrdersViewModel.OrderItemViewModel overdue = viewModel.Orders.Single(o => o.Id == 2);
        Assert.Equal("Петров Иван", overdue.ClientName);
        Assert.Equal("Сборка", overdue.BouquetName);
        Assert.Equal("в сборке", overdue.StatusText);
        Assert.Equal("—", overdue.DeliveryText);
        Assert.Equal("360,00 ₽", overdue.TotalText); // 2 × 120,00 + 120,00 (упаковка)
        Assert.Equal("просрочен", overdue.OverdueText);

        // Готовый, доставленный и отменённый не считаются просроченными.
        Assert.Equal("готов", viewModel.Orders.Single(o => o.Id == 5).StatusText);
        Assert.Equal("—", viewModel.Orders.Single(o => o.Id == 5).OverdueText);
        Assert.Equal("доставлен", viewModel.Orders.Single(o => o.Id == 3).StatusText);
        Assert.Equal("—", viewModel.Orders.Single(o => o.Id == 3).OverdueText);
        Assert.Equal("отменён", viewModel.Orders.Single(o => o.Id == 4).StatusText);
        Assert.Equal("—", viewModel.Orders.Single(o => o.Id == 4).OverdueText);

        // Дефолты формы.
        Assert.Equal(2, viewModel.ClientOptions.Count);
        Assert.Equal(2, viewModel.BouquetOptions.Count);
        Assert.Equal("Иванова Анна", viewModel.EditClient!.Name);
        Assert.Equal("Нежность", viewModel.EditBouquet!.Name);
        Assert.Equal("18.12.2026", viewModel.EditCreatedOnText);
        Assert.Equal("18.12.2026", viewModel.EditReadyOnText);
        Assert.False(viewModel.EditDeliveryNeeded);
        Assert.Equal($"Букет: {MoneyText.Format(2_500_00)} · доставка не нужна", viewModel.PriceHint);
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
    }

    [Fact]
    public void Add_ValidWithoutDelivery_StoresOrderAndResetsForm()
    {
        Seed();
        OrdersViewModel viewModel = Create();
        viewModel.EditClient = viewModel.ClientOptions.Single(c => c.Id == 2);
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 2);
        viewModel.EditReadyOnText = "20.12.2026";
        viewModel.EditNote = "  к 20-му  ";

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
        Assert.Equal(360_00, saved.TotalKopecks);
        Assert.Equal("к 20-му", saved.Note);

        Assert.Equal("18.12.2026", viewModel.EditReadyOnText);
        Assert.Equal(string.Empty, viewModel.EditNote);
        Assert.Null(viewModel.SelectedOrder);

        OrdersViewModel.OrderItemViewModel row = Assert.Single(viewModel.Orders);
        Assert.Equal("Петров Иван", row.ClientName);
        Assert.Equal("Сборка", row.BouquetName);
        Assert.Equal("новый", row.StatusText);
        Assert.Equal("360,00 ₽", row.TotalText);
        Assert.Equal("—", row.OverdueText);
    }

    [Fact]
    public void Add_ValidWithDelivery_IncludesDeliveryCostInTotal()
    {
        Seed();
        OrdersViewModel viewModel = Create();
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 1);
        viewModel.EditReadyOnText = "20.12.2026";
        viewModel.EditDeliveryNeeded = true;
        viewModel.EditAddress = "ул. Мира, 5";
        viewModel.EditDeliveryDateText = "20.12.2026";
        viewModel.EditDeliveryCostText = "350,00";

        Assert.Equal(
            $"Букет: {MoneyText.Format(2_500_00)} + доставка: {MoneyText.Format(350_00)} = {MoneyText.Format(2_850_00)}",
            viewModel.PriceHint);

        viewModel.AddCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Order saved = Assert.Single(_orders.Orders);
        Assert.True(saved.DeliveryNeeded);
        Assert.Equal("ул. Мира, 5", saved.Address);
        Assert.Equal(new DateOnly(2026, 12, 20), saved.DeliveryDate);
        Assert.Equal(350_00, saved.DeliveryCostKopecks);
        Assert.Equal(2_850_00, saved.TotalKopecks);

        OrdersViewModel.OrderItemViewModel row = Assert.Single(viewModel.Orders);
        Assert.Equal("ул. Мира, 5, 20.12.2026, 350,00 ₽", row.DeliveryText);
        Assert.Equal(MoneyText.Format(2_850_00), row.TotalText);
    }

    [Fact]
    public void Add_CustomBouquetWithoutEnoughStock_ShowsExactValidation()
    {
        Seed();
        var rose = _flowers.Flowers[0];
        var kraft = _packaging.Packagings[0];
        _bouquets.Bouquets.Add(new Bouquet
        {
            Id = 3,
            Name = "Огромный",
            Kind = BouquetKind.Custom,
            Packaging = kraft,
            PackagingId = kraft.Id,
            Items = { new BouquetItem { Flower = rose, FlowerId = rose.Id, Quantity = 100 } },
        });
        OrdersViewModel viewModel = Create();
        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 3);
        viewModel.EditReadyOnText = "20.12.2026";

        viewModel.AddCommand.Execute(null);

        Assert.Equal("Не хватает цветов на остатках — заказ оформить нельзя.", viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
    }

    [Fact]
    public void Add_Validation_NoClientsOrBouquets_ShowsExactErrors()
    {
        OrdersViewModel viewModel = Create();
        viewModel.AddCommand.Execute(null);
        Assert.Equal("В справочнике нет клиентов — добавьте клиента.", viewModel.ValidationSummary);

        _clients.Clients.Add(new Client { Id = 1, Name = "Иванова Анна" });
        viewModel.Reload();
        viewModel.AddCommand.Execute(null);
        Assert.Equal("В каталоге нет букетов — добавьте букет.", viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
    }

    [Fact]
    public void Add_Validation_DatesAndDelivery()
    {
        Seed();
        OrdersViewModel viewModel = Create();

        viewModel.EditCreatedOnText = "";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Дата создания — дд.мм.гггг, например 18.12.2026.", viewModel.ValidationSummary);

        viewModel.EditCreatedOnText = "18.12.2026";
        viewModel.EditReadyOnText = "32.12.2026";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Срок готовности — дд.мм.гггг, например 20.12.2026.", viewModel.ValidationSummary);

        viewModel.EditReadyOnText = "17.12.2026";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Срок готовности не раньше даты создания.", viewModel.ValidationSummary);

        viewModel.EditReadyOnText = "20.12.2026";
        viewModel.EditDeliveryNeeded = true;
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Укажите адрес доставки.", viewModel.ValidationSummary);

        viewModel.EditAddress = "ул. Мира, 5";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Дата доставки — дд.мм.гггг, например 20.12.2026.", viewModel.ValidationSummary);

        viewModel.EditDeliveryDateText = "20.12.2026";
        viewModel.EditDeliveryCostText = "дорого";
        viewModel.AddCommand.Execute(null);
        Assert.Equal("Стоимость доставки — число рублей, например 350,00.", viewModel.ValidationSummary);
        Assert.Empty(_orders.Orders);
    }

    [Fact]
    public void SelectingOrder_LoadsFieldsAndCommands_AndSaveUpdates()
    {
        Seed();
        AddOrder(
            1, 1, 1, new DateOnly(2026, 12, 20),
            delivery: true, address: "ул. Ленина, 12", deliveryDate: new DateOnly(2026, 12, 20),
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
        Assert.Equal(1, viewModel.SelectedOrder!.Id);
        Assert.Equal(MoneyText.Format(2_900_00), Assert.Single(viewModel.Orders).TotalText); // 2500 + 400
    }

    [Fact]
    public void StatusCommands_CanExecuteByStatus()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.New);
        AddOrder(2, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.InProgress);
        AddOrder(3, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.Ready);
        AddOrder(4, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.Delivered);
        AddOrder(5, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.Cancelled);
        OrdersViewModel viewModel = Create();

        void Select(long id) => viewModel.SelectedOrder = viewModel.Orders.Single(o => o.Id == id);

        Select(1); // новый
        Assert.True(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.False(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));
        Assert.True(viewModel.SaveChangesCommand.CanExecute(null));

        Select(2); // в сборке
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.True(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.False(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));
        Assert.True(viewModel.SaveChangesCommand.CanExecute(null));

        Select(3); // готов
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.True(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));

        Select(4); // доставлен — терминальный
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.MarkReadyCommand.CanExecute(null));
        Assert.False(viewModel.MarkDeliveredCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));

        Select(5); // отменён — терминальный
        Assert.False(viewModel.MarkInProgressCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
        Assert.False(viewModel.SaveChangesCommand.CanExecute(null));
    }

    [Fact]
    public void MarkInProgress_Ready_Delivered_ChainChangesStatusAndMessages()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20));
        OrdersViewModel viewModel = Create();
        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);

        viewModel.MarkInProgressCommand.Execute(null);
        Assert.Equal(OrderStatus.InProgress, _orders.Orders[0].Status);
        Assert.Equal("Заказ №1: статус «в сборке».", viewModel.SuccessMessage);
        Assert.Equal("в сборке", Assert.Single(viewModel.Orders).StatusText);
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
    }

    [Fact]
    public void Cancel_SetsCancelledStatus()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20));
        OrdersViewModel viewModel = Create();
        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);

        viewModel.CancelCommand.Execute(null);

        Assert.Equal(OrderStatus.Cancelled, _orders.Orders[0].Status);
        Assert.Equal("Заказ №1: статус «отменён».", viewModel.SuccessMessage);
        Assert.Equal("отменён", Assert.Single(viewModel.Orders).StatusText);
        Assert.False(viewModel.CancelCommand.CanExecute(null));
    }

    [Fact]
    public void ChangeStatusError_ShowsValidationAndKeepsStatus()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20), OrderStatus.InProgress);
        OrdersViewModel viewModel = Create();
        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);
        _orders.ChangeStatusError = "Не хватает остатка цветка «Роза»: нужно 20, доступно 15.";

        viewModel.MarkReadyCommand.Execute(null);

        Assert.Equal("Не хватает остатка цветка «Роза»: нужно 20, доступно 15.", viewModel.ValidationSummary);
        Assert.Equal(OrderStatus.InProgress, _orders.Orders[0].Status);
        Assert.Equal("в сборке", Assert.Single(viewModel.Orders).StatusText);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
    }

    [Fact]
    public void NewCommand_ResetsSelectionAndForm()
    {
        Seed();
        AddOrder(1, 1, 1, new DateOnly(2026, 12, 20));
        OrdersViewModel viewModel = Create();
        viewModel.SelectedOrder = Assert.Single(viewModel.Orders);
        viewModel.EditAddress = "что-то";

        viewModel.NewCommand.Execute(null);

        Assert.Null(viewModel.SelectedOrder);
        Assert.Equal("18.12.2026", viewModel.EditCreatedOnText);
        Assert.Equal("18.12.2026", viewModel.EditReadyOnText);
        Assert.False(viewModel.EditDeliveryNeeded);
        Assert.Equal(string.Empty, viewModel.EditAddress);
        Assert.Equal(string.Empty, viewModel.EditNote);
        Assert.Equal("Иванова Анна", viewModel.EditClient!.Name);
    }

    [Fact]
    public void Reload_RecalculatesOverdueOnly_TotalStaysFixed_WhenClockMoves()
    {
        Seed();
        AddOrder(2, 2, 2, new DateOnly(2026, 12, 19), OrderStatus.New); // сборка 2 розы + Крафт, сумма 360,00
        OrdersViewModel viewModel = Create();
        Assert.Equal("360,00 ₽", Assert.Single(viewModel.Orders).TotalText);
        Assert.Equal("—", Assert.Single(viewModel.Orders).OverdueText);

        // 20.12: партия 19.12 завяла → актуальная сборка 2 × 150,00 + 120,00 = 420,00;
        // сумма заказа зафиксирована в 360,00, срок 19.12 прошёл.
        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        OrdersViewModel.OrderItemViewModel row = Assert.Single(viewModel.Orders);
        Assert.Equal("360,00 ₽", row.TotalText);
        Assert.Equal("просрочен", row.OverdueText);
        Assert.Equal(420_00, viewModel.BouquetOptions.Single(b => b.Id == 2).PriceKopecks);
    }

    [Fact]
    public void Save_RecalculatesTotal_ToMatchPriceHint()
    {
        Seed();
        AddOrder(2, 2, 1, new DateOnly(2026, 12, 20), OrderStatus.New); // 2 500,00
        OrdersViewModel viewModel = Create();
        viewModel.SelectedOrder = viewModel.Orders.Single(o => o.Id == 2);
        Assert.Equal(MoneyText.Format(2_500_00), viewModel.SelectedOrder!.TotalText);

        viewModel.EditBouquet = viewModel.BouquetOptions.Single(b => b.Id == 2);

        Assert.Contains(MoneyText.Format(360_00), viewModel.PriceHint);
        viewModel.SaveChangesCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Order saved = _orders.Orders.Single(o => o.Id == 2);
        Assert.Equal(2, saved.BouquetId);
        Assert.Equal(360_00, saved.TotalKopecks);
        Assert.Equal("360,00 ₽", viewModel.Orders.Single(o => o.Id == 2).TotalText);
    }

    [Fact]
    public void MainViewModel_ShowOrdersCommand_CallsDialogAndReloads()
    {
        Seed();
        var dialogs = new FakeDialogService();
        var main = new MainViewModel(_bouquets, _batches, _flowers, _settings, _clock, dialogs);
        Assert.True(main.ShowOrdersCommand.CanExecute(null));

        main.ShowOrdersCommand.Execute(null);

        Assert.Equal(1, dialogs.OrdersShown);
    }
}
