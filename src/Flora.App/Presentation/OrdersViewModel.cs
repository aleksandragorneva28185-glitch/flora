using System.Collections.ObjectModel;
using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Flora.Core.Time;

namespace Flora.App.Presentation;

/// <summary>
/// Окно заказов (ФТ-6): заказ клиента — готовый букет или сборка, даты
/// создания и срока готовности, статус по цепочке (новый → в сборке →
/// готов → доставлен; отмена из любого незавершённого), доставка
/// (адрес, дата, стоимость — входит в сумму заказа), просрочка срока
/// готовности. Смена статуса «готов» списывает состав с остатков,
/// отмена из «готов» возвращает его — это делает репозиторий заказов.
/// </summary>
public sealed class OrdersViewModel : ViewModelBase
{
    private readonly IOrderRepository _orders;
    private readonly IClientRepository _clients;
    private readonly IBouquetRepository _bouquets;
    private readonly IFlowerBatchRepository _batches;
    private readonly IFlowerRepository _flowers;
    private readonly ISettingsRepository _settings;
    private readonly IClock _clock;

    private OrderItemViewModel? _selectedOrder;
    private ClientOption? _editClient;
    private BouquetOption? _editBouquet;
    private string _editCreatedOnText;
    private string _editReadyOnText;
    private bool _editDeliveryNeeded;
    private string _editAddress = string.Empty;
    private string _editDeliveryDateText = string.Empty;
    private string _editDeliveryCostText = string.Empty;
    private string _editNote = string.Empty;
    private string _priceHint = string.Empty;
    private string _validationSummary = string.Empty;
    private string _successMessage = string.Empty;

    public OrdersViewModel(
        IOrderRepository orders,
        IClientRepository clients,
        IBouquetRepository bouquets,
        IFlowerBatchRepository batches,
        IFlowerRepository flowers,
        ISettingsRepository settings,
        IClock clock)
    {
        _orders = orders;
        _clients = clients;
        _bouquets = bouquets;
        _batches = batches;
        _flowers = flowers;
        _settings = settings;
        _clock = clock;

        _editCreatedOnText = Today().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        _editReadyOnText = _editCreatedOnText;

        Orders = new ObservableCollection<OrderItemViewModel>();
        ClientOptions = new ObservableCollection<ClientOption>();
        BouquetOptions = new ObservableCollection<BouquetOption>();

        AddCommand = new RelayCommand(Add);
        SaveChangesCommand = new RelayCommand(SaveChanges, CanEditSelected);
        MarkInProgressCommand = new RelayCommand(
            () => ChangeStatus(OrderStatus.InProgress),
            () => SelectedOrder?.Status == OrderStatus.New);
        MarkReadyCommand = new RelayCommand(
            () => ChangeStatus(OrderStatus.Ready),
            () => SelectedOrder?.Status == OrderStatus.InProgress);
        MarkDeliveredCommand = new RelayCommand(
            () => ChangeStatus(OrderStatus.Delivered),
            () => SelectedOrder?.Status == OrderStatus.Ready);
        CancelCommand = new RelayCommand(
            () => ChangeStatus(OrderStatus.Cancelled),
            () => SelectedOrder is not null
                && SelectedOrder.Status is OrderStatus.New or OrderStatus.InProgress or OrderStatus.Ready);
        NewCommand = new RelayCommand(ResetForm);

        Reload();
    }

    public ObservableCollection<OrderItemViewModel> Orders { get; }

    public ObservableCollection<ClientOption> ClientOptions { get; }

    public ObservableCollection<BouquetOption> BouquetOptions { get; }

    public OrderItemViewModel? SelectedOrder
    {
        get => _selectedOrder;
        set
        {
            if (SetProperty(ref _selectedOrder, value))
            {
                LoadSelectedIntoForm(value);
                RaiseCommandStates();
            }
        }
    }

    public ClientOption? EditClient
    {
        get => _editClient;
        set => SetProperty(ref _editClient, value);
    }

    public BouquetOption? EditBouquet
    {
        get => _editBouquet;
        set
        {
            if (SetProperty(ref _editBouquet, value))
            {
                UpdatePriceHint();
            }
        }
    }

    public string EditCreatedOnText
    {
        get => _editCreatedOnText;
        set => SetProperty(ref _editCreatedOnText, value);
    }

    public string EditReadyOnText
    {
        get => _editReadyOnText;
        set => SetProperty(ref _editReadyOnText, value);
    }

    public bool EditDeliveryNeeded
    {
        get => _editDeliveryNeeded;
        set
        {
            if (SetProperty(ref _editDeliveryNeeded, value))
            {
                UpdatePriceHint();
            }
        }
    }

    public string EditAddress
    {
        get => _editAddress;
        set => SetProperty(ref _editAddress, value);
    }

    public string EditDeliveryDateText
    {
        get => _editDeliveryDateText;
        set => SetProperty(ref _editDeliveryDateText, value);
    }

    public string EditDeliveryCostText
    {
        get => _editDeliveryCostText;
        set
        {
            if (SetProperty(ref _editDeliveryCostText, value))
            {
                UpdatePriceHint();
            }
        }
    }

    public string EditNote
    {
        get => _editNote;
        set => SetProperty(ref _editNote, value);
    }

    /// <summary>Подсказка суммы заказа: букет + доставка = итог.</summary>
    public string PriceHint
    {
        get => _priceHint;
        private set => SetProperty(ref _priceHint, value);
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    public string SuccessMessage
    {
        get => _successMessage;
        private set => SetProperty(ref _successMessage, value);
    }

    public RelayCommand AddCommand { get; }

    public RelayCommand SaveChangesCommand { get; }

    public RelayCommand MarkInProgressCommand { get; }

    public RelayCommand MarkReadyCommand { get; }

    public RelayCommand MarkDeliveredCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand NewCommand { get; }

    public void Reload()
    {
        long? selectedOrderId = SelectedOrder?.Id;
        ClientOption? previousClient = EditClient;
        BouquetOption? previousBouquet = EditBouquet;

        Dictionary<long, Flower> flowers = _flowers.ListAll().ToDictionary(f => f.Id);
        ShelfPolicy policy = ShelfPolicy.From(_settings);
        DateOnly today = Today();
        IReadOnlyList<StockOffer> offers = BouquetPriceEngine.BuildOffers(
            _batches.ListAll(), flowers, today, policy);

        ClientOptions.Clear();
        foreach (Client client in _clients.ListAll())
        {
            ClientOptions.Add(new ClientOption(client.Id, client.Name));
        }

        EditClient = previousClient is not null
            ? ClientOptions.FirstOrDefault(c => c.Id == previousClient.Id) ?? ClientOptions.FirstOrDefault()
            : ClientOptions.FirstOrDefault();

        BouquetOptions.Clear();
        foreach (Bouquet bouquet in _bouquets.ListAll())
        {
            long? price = bouquet.Kind == BouquetKind.Ready
                ? bouquet.PriceKopecks
                : bouquet.Items.Count == 0
                    ? null
                    : BouquetPriceEngine.CustomPriceKopecks(
                        bouquet.Items.Select(i => new BouquetLine(i.FlowerId, i.Quantity)).ToList(),
                        offers,
                        bouquet.Packaging?.PriceKopecks ?? 0);
            BouquetOptions.Add(new BouquetOption(
                bouquet.Id, bouquet.Name, bouquet.Kind == BouquetKind.Custom, price));
        }

        EditBouquet = previousBouquet is not null
            ? BouquetOptions.FirstOrDefault(b => b.Id == previousBouquet.Id) ?? BouquetOptions.FirstOrDefault()
            : BouquetOptions.FirstOrDefault();

        Orders.Clear();
        foreach (Order order in _orders.ListAll())
        {
            string clientName = order.Client?.Name
                ?? ClientOptions.FirstOrDefault(c => c.Id == order.ClientId)?.Name
                ?? "—";
            string bouquetName = order.Bouquet?.Name
                ?? BouquetOptions.FirstOrDefault(b => b.Id == order.BouquetId)?.Name
                ?? "—";
            bool overdue = OrderEngine.IsOverdue(order.Status, order.ReadyOn, today);
            Orders.Add(new OrderItemViewModel(
                order.Id,
                clientName,
                bouquetName,
                order.CreatedOn,
                order.ReadyOn,
                order.Status,
                order.DeliveryNeeded,
                order.Address,
                order.DeliveryDate,
                order.DeliveryCostKopecks,
                order.Note,
                order.TotalKopecks,
                overdue));
        }

        if (selectedOrderId is long id)
        {
            SelectedOrder = Orders.FirstOrDefault(o => o.Id == id);
        }

        RaiseCommandStates();
        UpdatePriceHint();
    }

    private void Add()
    {
        if (!TryBuildOrder(0, out Order? order))
        {
            return;
        }

        try
        {
            _orders.Add(order!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ValidationSummary = ex.Message;
            return;
        }

        ValidationSummary = string.Empty;
        SuccessMessage = $"Заказ №{order!.Id} добавлен.";
        ResetForm();
        Reload();
    }

    private void SaveChanges()
    {
        if (SelectedOrder is null)
        {
            return;
        }

        if (!TryBuildOrder(SelectedOrder.Id, out Order? order))
        {
            return;
        }

        long id = SelectedOrder.Id;
        try
        {
            _orders.Update(order!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ValidationSummary = ex.Message;
            return;
        }

        ValidationSummary = string.Empty;
        SuccessMessage = $"Заказ №{id} сохранён.";
        Reload();
        SelectedOrder = Orders.FirstOrDefault(o => o.Id == id);
    }

    private void ChangeStatus(OrderStatus target)
    {
        if (SelectedOrder is null)
        {
            return;
        }

        long id = SelectedOrder.Id;
        try
        {
            _orders.ChangeStatus(id, target, Today());
        }
        catch (InvalidOperationException ex)
        {
            ValidationSummary = ex.Message;
            SuccessMessage = string.Empty;
            return;
        }

        ValidationSummary = string.Empty;
        SuccessMessage = $"Заказ №{id}: статус «{OrderStatusText.For(target)}».";
        Reload();
        SelectedOrder = Orders.FirstOrDefault(o => o.Id == id);
    }

    private void ResetForm()
    {
        if (SelectedOrder is not null)
        {
            SelectedOrder = null;
        }
        else
        {
            ClearForm();
            UpdatePriceHint();
        }
    }

    private void ClearForm()
    {
        EditClient = ClientOptions.FirstOrDefault();
        EditBouquet = BouquetOptions.FirstOrDefault();
        EditCreatedOnText = Today().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        EditReadyOnText = EditCreatedOnText;
        EditDeliveryNeeded = false;
        EditAddress = string.Empty;
        EditDeliveryDateText = string.Empty;
        EditDeliveryCostText = string.Empty;
        EditNote = string.Empty;
    }

    private void LoadSelectedIntoForm(OrderItemViewModel? value)
    {
        if (value is null)
        {
            ClearForm();
            UpdatePriceHint();
            return;
        }

        Order? order = _orders.GetById(value.Id);
        if (order is null)
        {
            ClearForm();
            UpdatePriceHint();
            return;
        }

        EditClient = ClientOptions.FirstOrDefault(c => c.Id == order.ClientId) ?? ClientOptions.FirstOrDefault();
        EditBouquet = BouquetOptions.FirstOrDefault(b => b.Id == order.BouquetId) ?? BouquetOptions.FirstOrDefault();
        EditCreatedOnText = order.CreatedOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        EditReadyOnText = order.ReadyOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        EditDeliveryNeeded = order.DeliveryNeeded;
        EditAddress = order.Address ?? string.Empty;
        EditDeliveryDateText = order.DeliveryDate is DateOnly date
            ? date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
            : string.Empty;
        EditDeliveryCostText = order.DeliveryNeeded
            ? MoneyText.FormatForEdit(order.DeliveryCostKopecks)
            : string.Empty;
        EditNote = order.Note ?? string.Empty;
        UpdatePriceHint();
    }

    private bool TryBuildOrder(long id, out Order? order)
    {
        order = null;
        if (ClientOptions.Count == 0)
        {
            ValidationSummary = "В справочнике нет клиентов — добавьте клиента.";
            return false;
        }

        if (EditClient is null)
        {
            ValidationSummary = "Выберите клиента.";
            return false;
        }

        if (BouquetOptions.Count == 0)
        {
            ValidationSummary = "В каталоге нет букетов — добавьте букет.";
            return false;
        }

        if (EditBouquet is null)
        {
            ValidationSummary = "Выберите букет.";
            return false;
        }

        if (!DateOnly.TryParseExact(
                EditCreatedOnText.Trim(),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly createdOn))
        {
            ValidationSummary = "Дата создания — дд.мм.гггг, например 18.12.2026.";
            return false;
        }

        if (!DateOnly.TryParseExact(
                EditReadyOnText.Trim(),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly readyOn))
        {
            ValidationSummary = "Срок готовности — дд.мм.гггг, например 20.12.2026.";
            return false;
        }

        if (readyOn < createdOn)
        {
            ValidationSummary = "Срок готовности не раньше даты создания.";
            return false;
        }

        string? address = null;
        DateOnly? deliveryDate = null;
        long deliveryCost = 0;
        if (EditDeliveryNeeded)
        {
            address = EditAddress.Trim();
            if (address.Length == 0)
            {
                ValidationSummary = "Укажите адрес доставки.";
                return false;
            }

            if (!DateOnly.TryParseExact(
                    EditDeliveryDateText.Trim(),
                    "dd.MM.yyyy",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateOnly parsedDeliveryDate))
            {
                ValidationSummary = "Дата доставки — дд.мм.гггг, например 20.12.2026.";
                return false;
            }

            deliveryDate = parsedDeliveryDate;

            if (!MoneyParser.TryParse(EditDeliveryCostText, out deliveryCost))
            {
                ValidationSummary = "Стоимость доставки — число рублей, например 350,00.";
                return false;
            }
        }

        long? total = OrderEngine.TotalKopecks(
            EditBouquet.PriceKopecks, EditDeliveryNeeded, deliveryCost);
        if (total is null)
        {
            ValidationSummary = "Не хватает цветов на остатках — заказ оформить нельзя.";
            return false;
        }

        order = new Order
        {
            Id = id,
            ClientId = EditClient.Id,
            BouquetId = EditBouquet.Id,
            CreatedOn = createdOn,
            ReadyOn = readyOn,
            Status = id == 0 ? OrderStatus.New : SelectedOrder?.Status ?? OrderStatus.New,
            DeliveryNeeded = EditDeliveryNeeded,
            Address = address,
            DeliveryDate = deliveryDate,
            DeliveryCostKopecks = deliveryCost,
            TotalKopecks = total.Value,
            Note = Normalize(EditNote),
        };
        return true;
    }

    private bool CanEditSelected() =>
        SelectedOrder is { Status: OrderStatus.New or OrderStatus.InProgress };

    private void RaiseCommandStates()
    {
        SaveChangesCommand.RaiseCanExecuteChanged();
        MarkInProgressCommand.RaiseCanExecuteChanged();
        MarkReadyCommand.RaiseCanExecuteChanged();
        MarkDeliveredCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
    }

    private void UpdatePriceHint()
    {
        if (EditBouquet is null)
        {
            PriceHint = "Выберите букет.";
            return;
        }

        long delivery = 0;
        if (EditDeliveryNeeded && !MoneyParser.TryParse(EditDeliveryCostText, out delivery))
        {
            PriceHint = "Стоимость доставки — число рублей.";
            return;
        }

        long? total = OrderEngine.TotalKopecks(
            EditBouquet.PriceKopecks, EditDeliveryNeeded, delivery);
        if (EditBouquet.PriceKopecks is null || total is null)
        {
            PriceHint = "Цена букета: — (не хватает цветов на остатках).";
            return;
        }

        PriceHint = EditDeliveryNeeded
            ? $"Букет: {MoneyText.Format(EditBouquet.PriceKopecks.Value)} + доставка: "
              + $"{MoneyText.Format(delivery)} = {MoneyText.Format(total.Value)}"
            : $"Букет: {MoneyText.Format(EditBouquet.PriceKopecks.Value)} · доставка не нужна";
    }

    private DateOnly Today() => DateOnly.FromDateTime(_clock.Now);

    private static string? Normalize(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public sealed record ClientOption(long Id, string Name);

    public sealed record BouquetOption(long Id, string Name, bool IsCustom, long? PriceKopecks);

    public sealed record OrderItemViewModel(
        long Id,
        string ClientName,
        string BouquetName,
        DateOnly CreatedOn,
        DateOnly ReadyOn,
        OrderStatus Status,
        bool DeliveryNeeded,
        string? Address,
        DateOnly? DeliveryDate,
        long DeliveryCostKopecks,
        string? Note,
        long TotalKopecks,
        bool IsOverdue)
    {
        public string CreatedText => CreatedOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public string ReadyText => ReadyOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public string StatusText => OrderStatusText.For(Status);

        public string DeliveryText => DeliveryNeeded
            ? $"{Address ?? "—"}, "
              + $"{(DeliveryDate is DateOnly date ? date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : "—")}, "
              + $"{MoneyText.Format(DeliveryCostKopecks)}"
            : "—";

        /// <summary>Сумма заказа, зафиксированная при оформлении (букет + доставка).</summary>
        public string TotalText => MoneyText.Format(TotalKopecks);

        public string OverdueText => IsOverdue ? "просрочен" : "—";
    }
}
