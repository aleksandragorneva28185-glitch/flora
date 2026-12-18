using System.Collections.ObjectModel;
using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Flora.Core.Time;

namespace Flora.App.Presentation;

/// <summary>
/// Конструктор букета из имеющихся цветов (ФТ-5): показывает доступные
/// партии с остатком, сроком и ценой с учётом уценки; состав собирается
/// строками «цветок — количество» с лимитом по суммарному остатку цветка;
/// итог = сумма (цена цветка с уценкой × количество) + упаковка —
/// показывается до сохранения. Сохранение — букет «в сборке» или сразу
/// заказ клиенту (ФТ-5.4). Норматив — finance-rules.md, раздел 6.
/// </summary>
public sealed class BuilderViewModel : ViewModelBase
{
    private readonly IFlowerRepository _flowers;
    private readonly IPackagingRepository _packaging;
    private readonly IBouquetRepository _bouquets;
    private readonly IFlowerBatchRepository _batches;
    private readonly IClientRepository _clients;
    private readonly IOrderRepository _orders;
    private readonly ISettingsRepository _settings;
    private readonly IClock _clock;

    private Dictionary<long, string> _flowerNames = new();
    private IReadOnlyList<StockOffer> _offers = Array.Empty<StockOffer>();
    private IReadOnlyDictionary<long, int> _available = new Dictionary<long, int>();

    private string _name = string.Empty;
    private string _note = string.Empty;
    private PackagingOption? _selectedPackaging;
    private FlowerOption? _newFlower;
    private string _newQuantityText = "1";
    private CompositionLineViewModel? _selectedLine;
    private string _priceSummary = string.Empty;
    private string _totalPriceText = string.Empty;
    private string _validationSummary = string.Empty;
    private string _successMessage = string.Empty;
    private ClientOption? _selectedClient;
    private string _orderReadyOnText;

    public BuilderViewModel(
        IFlowerRepository flowers,
        IPackagingRepository packaging,
        IBouquetRepository bouquets,
        IFlowerBatchRepository batches,
        IClientRepository clients,
        IOrderRepository orders,
        ISettingsRepository settings,
        IClock clock)
    {
        _flowers = flowers;
        _packaging = packaging;
        _bouquets = bouquets;
        _batches = batches;
        _clients = clients;
        _orders = orders;
        _settings = settings;
        _clock = clock;

        _orderReadyOnText = clock.Now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        Offers = new ObservableCollection<StockOfferViewModel>();
        FlowerOptions = new ObservableCollection<FlowerOption>();
        PackagingOptions = new ObservableCollection<PackagingOption>();
        Composition = new ObservableCollection<CompositionLineViewModel>();
        ClientOptions = new ObservableCollection<ClientOption>();

        AddLineCommand = new RelayCommand(AddLine);
        RemoveLineCommand = new RelayCommand(RemoveLine, () => SelectedLine is not null);
        SaveCommand = new RelayCommand(Save);
        ClearCommand = new RelayCommand(Clear);
        PlaceOrderCommand = new RelayCommand(PlaceOrder);

        Reload();
    }

    /// <summary>Предложения склада: партии с остатком, сроком и ценой с уценкой.</summary>
    public ObservableCollection<StockOfferViewModel> Offers { get; }

    /// <summary>Цветы, доступные для состава: суммарный остаток по цветку.</summary>
    public ObservableCollection<FlowerOption> FlowerOptions { get; }

    /// <summary>Упаковка для выбора: первая позиция — «без упаковки».</summary>
    public ObservableCollection<PackagingOption> PackagingOptions { get; }

    /// <summary>Состав собираемого букета.</summary>
    public ObservableCollection<CompositionLineViewModel> Composition { get; }

    /// <summary>Клиенты для оформления заказа (ФТ-5.4).</summary>
    public ObservableCollection<ClientOption> ClientOptions { get; }

    public ClientOption? SelectedClient
    {
        get => _selectedClient;
        set => SetProperty(ref _selectedClient, value);
    }

    /// <summary>Срок готовности заказа, дд.мм.гггг (по умолчанию сегодня).</summary>
    public string OrderReadyOnText
    {
        get => _orderReadyOnText;
        set => SetProperty(ref _orderReadyOnText, value);
    }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string Note
    {
        get => _note;
        set => SetProperty(ref _note, value);
    }

    public PackagingOption? SelectedPackaging
    {
        get => _selectedPackaging;
        set
        {
            if (SetProperty(ref _selectedPackaging, value))
            {
                UpdatePrices();
            }
        }
    }

    public FlowerOption? NewFlower
    {
        get => _newFlower;
        set => SetProperty(ref _newFlower, value);
    }

    public string NewQuantityText
    {
        get => _newQuantityText;
        set => SetProperty(ref _newQuantityText, value);
    }

    public CompositionLineViewModel? SelectedLine
    {
        get => _selectedLine;
        set
        {
            if (SetProperty(ref _selectedLine, value))
            {
                RemoveLineCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Разбивка цены до сохранения: «Цветы: … · упаковка: … · итог: …».</summary>
    public string PriceSummary
    {
        get => _priceSummary;
        private set => SetProperty(ref _priceSummary, value);
    }

    /// <summary>Итоговая цена букета числом или «—».</summary>
    public string TotalPriceText
    {
        get => _totalPriceText;
        private set => SetProperty(ref _totalPriceText, value);
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    /// <summary>Сообщение об успешном сохранении букета.</summary>
    public string SuccessMessage
    {
        get => _successMessage;
        private set => SetProperty(ref _successMessage, value);
    }

    public RelayCommand AddLineCommand { get; }

    public RelayCommand RemoveLineCommand { get; }

    public RelayCommand SaveCommand { get; }

    public RelayCommand ClearCommand { get; }

    /// <summary>Оформить заказ клиенту: букет «в сборке» + заказ «новый» (ФТ-5.4).</summary>
    public RelayCommand PlaceOrderCommand { get; }

    public void Reload()
    {
        long? selectedFlowerId = NewFlower?.Id;
        long? selectedPackagingId = SelectedPackaging?.Id;

        List<Flower> flowers = _flowers.ListAll().ToList();
        _flowerNames = flowers.ToDictionary(f => f.Id, f => f.Name);
        Dictionary<long, Flower> flowerById = flowers.ToDictionary(f => f.Id);

        ShelfPolicy policy = ShelfPolicy.From(_settings);
        DateOnly today = DateOnly.FromDateTime(_clock.Now);
        _offers = BouquetPriceEngine.BuildOffers(_batches.ListAll(), flowerById, today, policy);
        _available = BouquetPriceEngine.AvailableByFlower(_offers);

        Offers.Clear();
        foreach (StockOffer offer in _offers
                     .OrderBy(o => _flowerNames.GetValueOrDefault(o.FlowerId, string.Empty), StringComparer.Ordinal)
                     .ThenBy(o => o.ExpiresOn)
                     .ThenBy(o => o.BatchId))
        {
            Flower flower = flowerById[offer.FlowerId];
            BatchShelfState state = DiscountEngine.Evaluate(
                flower.PriceKopecks, offer.ExpiresOn, today, policy);
            Offers.Add(new StockOfferViewModel(
                offer.BatchId,
                flower.Name,
                offer.ExpiresOn,
                state.DaysLeft,
                ShelfStatusText.For(state),
                offer.Remaining,
                offer.UnitPriceKopecks));
        }

        FlowerOptions.Clear();
        foreach (Flower flower in flowers.Where(f => _available.GetValueOrDefault(f.Id) > 0))
        {
            FlowerOptions.Add(new FlowerOption(flower.Id, flower.Name, _available[flower.Id]));
        }

        NewFlower = selectedFlowerId is long flowerId
            ? FlowerOptions.FirstOrDefault(f => f.Id == flowerId) ?? FlowerOptions.FirstOrDefault()
            : FlowerOptions.FirstOrDefault();

        PackagingOptions.Clear();
        PackagingOptions.Add(new PackagingOption(null, "— без упаковки —", 0));
        foreach (Packaging item in _packaging.ListAll())
        {
            PackagingOptions.Add(new PackagingOption(item.Id, item.Name, item.PriceKopecks));
        }

        SelectedPackaging = selectedPackagingId is long packagingId
            ? PackagingOptions.FirstOrDefault(p => p.Id == packagingId) ?? PackagingOptions[0]
            : PackagingOptions[0];

        long? selectedClientId = SelectedClient?.Id;
        ClientOptions.Clear();
        foreach (Client client in _clients.ListAll())
        {
            ClientOptions.Add(new ClientOption(client.Id, client.Name));
        }

        SelectedClient = selectedClientId is long clientId
            ? ClientOptions.FirstOrDefault(c => c.Id == clientId) ?? ClientOptions.FirstOrDefault()
            : ClientOptions.FirstOrDefault();

        UpdatePrices();
    }

    private void AddLine()
    {
        if (NewFlower is null)
        {
            ValidationSummary = "Выберите цветок.";
            return;
        }

        if (!int.TryParse(
                NewQuantityText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int quantity)
            || quantity <= 0)
        {
            ValidationSummary = "Количество — целое число больше нуля.";
            return;
        }

        if (Composition.Any(c => c.FlowerId == NewFlower.Id))
        {
            ValidationSummary = $"Цветок «{NewFlower.Name}» уже есть в составе — уберите строку и добавьте заново.";
            return;
        }

        if (quantity > NewFlower.Available)
        {
            ValidationSummary = $"Нельзя больше остатка: доступно {NewFlower.Available} шт. «{NewFlower.Name}».";
            return;
        }

        var line = new CompositionLineViewModel(NewFlower.Id, NewFlower.Name, quantity);
        Composition.Add(line);
        SelectedLine = line;
        NewQuantityText = "1";
        ValidationSummary = string.Empty;
        SuccessMessage = string.Empty;
        UpdatePrices();
    }

    private void RemoveLine()
    {
        if (SelectedLine is null)
        {
            return;
        }

        Composition.Remove(SelectedLine);
        SelectedLine = null;
        ValidationSummary = string.Empty;
        SuccessMessage = string.Empty;
        UpdatePrices();
    }

    private void Save()
    {
        if (!TryBuildBouquet(out Bouquet? bouquet))
        {
            return;
        }

        try
        {
            _bouquets.Add(bouquet!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ValidationSummary = ex.Message;
            return;
        }

        CompleteSuccess($"Букет «{bouquet!.Name}» сохранён в каталоге как «в сборке».");
    }

    private void PlaceOrder()
    {
        if (SelectedClient is null)
        {
            ValidationSummary = ClientOptions.Count == 0
                ? "В справочнике нет клиентов — добавьте клиента."
                : "Выберите клиента для заказа.";
            return;
        }

        if (!DateOnly.TryParseExact(
                OrderReadyOnText.Trim(),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly readyOn))
        {
            ValidationSummary = "Срок готовности — дд.мм.гггг, например 20.12.2026.";
            return;
        }

        DateOnly today = DateOnly.FromDateTime(_clock.Now);
        if (readyOn < today)
        {
            ValidationSummary = "Срок готовности не раньше сегодняшнего дня.";
            return;
        }

        if (!TryBuildBouquet(out Bouquet? bouquet))
        {
            return;
        }

        long totalKopecks = BouquetPriceEngine.CustomPriceKopecks(
            Lines(), _offers, PackagingPrice())!.Value;

        try
        {
            long bouquetId = _bouquets.Add(bouquet!);
            var order = new Order
            {
                ClientId = SelectedClient.Id,
                BouquetId = bouquetId,
                CreatedOn = today,
                ReadyOn = readyOn,
                Status = OrderStatus.New,
                DeliveryNeeded = false,
                DeliveryCostKopecks = 0,
                TotalKopecks = totalKopecks,
            };
            _orders.Add(order);
            CompleteSuccess(
                $"Заказ №{order.Id} оформлен: букет «{bouquet!.Name}» (в сборке), клиент {SelectedClient.Name}.");
            OrderReadyOnText = today.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ValidationSummary = ex.Message;
        }
    }

    private bool TryBuildBouquet(out Bouquet? bouquet)
    {
        bouquet = null;
        string name = Name.Trim();
        if (name.Length == 0)
        {
            ValidationSummary = "Введите название букета.";
            return false;
        }

        if (_bouquets.ListAll().Any(b =>
                string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            ValidationSummary = $"Букет «{name}» уже есть в каталоге.";
            return false;
        }

        if (Composition.Count == 0)
        {
            ValidationSummary = "Добавьте хотя бы один цветок в состав.";
            return false;
        }

        if (BouquetPriceEngine.CustomPriceKopecks(Lines(), _offers, PackagingPrice()) is null)
        {
            ValidationSummary = "Не хватает цветов на остатках — измените состав.";
            return false;
        }

        bouquet = new Bouquet
        {
            Name = name,
            Kind = BouquetKind.Custom,
            PackagingId = SelectedPackaging?.Id,
            PriceKopecks = null,
            Note = Normalize(Note),
            Items = Composition
                .Select(c => new BouquetItem { FlowerId = c.FlowerId, Quantity = c.Quantity })
                .ToList(),
        };
        return true;
    }

    private void CompleteSuccess(string message)
    {
        ValidationSummary = string.Empty;
        SuccessMessage = message;
        Name = string.Empty;
        Note = string.Empty;
        Composition.Clear();
        SelectedLine = null;
        SelectedPackaging = PackagingOptions.FirstOrDefault();
        NewQuantityText = "1";
        Reload();
    }

    private void Clear()
    {
        Name = string.Empty;
        Note = string.Empty;
        Composition.Clear();
        SelectedLine = null;
        SelectedPackaging = PackagingOptions.FirstOrDefault();
        NewQuantityText = "1";
        ValidationSummary = string.Empty;
        SuccessMessage = string.Empty;
        UpdatePrices();
    }

    private void UpdatePrices()
    {
        if (Composition.Count == 0)
        {
            PriceSummary = "Состав пуст — итог: —";
            TotalPriceText = "—";
            return;
        }

        long packagingPrice = PackagingPrice();
        long? total = BouquetPriceEngine.CustomPriceKopecks(Lines(), _offers, packagingPrice);
        if (total is null)
        {
            PriceSummary = "Не хватает цветов на остатках — итог: —";
            TotalPriceText = "—";
            return;
        }

        long itemsPrice = total.Value - packagingPrice;
        string packagingText = packagingPrice > 0 ? MoneyText.Format(packagingPrice) : "—";
        PriceSummary = $"Цветы: {MoneyText.Format(itemsPrice)} · упаковка: {packagingText} · итог: {MoneyText.Format(total.Value)}";
        TotalPriceText = MoneyText.Format(total.Value);
    }

    private List<BouquetLine> Lines() =>
        Composition.Select(c => new BouquetLine(c.FlowerId, c.Quantity)).ToList();

    private long PackagingPrice() => SelectedPackaging?.PriceKopecks ?? 0;

    private static string? Normalize(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public sealed record StockOfferViewModel(
        long BatchId,
        string FlowerName,
        DateOnly ExpiresOn,
        int DaysLeft,
        string StatusText,
        int Remaining,
        long UnitPriceKopecks)
    {
        public string ExpiresText => ExpiresOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public string PriceText => MoneyText.Format(UnitPriceKopecks);
    }

    public sealed record FlowerOption(long Id, string Name, int Available);

    public sealed record PackagingOption(long? Id, string Name, long PriceKopecks);

    public sealed record CompositionLineViewModel(long FlowerId, string FlowerName, int Quantity);

    public sealed record ClientOption(long Id, string Name);
}
