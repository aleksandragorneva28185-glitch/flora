using System.Collections.ObjectModel;
using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Flora.Core.Time;

namespace Flora.App.Presentation;

/// <summary>
/// Окно поступлений: партии цветов (цветок, поставщик, количество,
/// дата поступления, срок годности, закупочная цена), ручное списание
/// с партии с причиной и датой, история списаний. Срок годности считается
/// от даты поступления и срока хранения цветка; дни до завядания, статус
/// («скоро завянет», «уценка N%», «завял») и цена со скидкой — по
/// текущей дате и настройкам (ShelfPolicy).
/// </summary>
public sealed class BatchesViewModel : ViewModelBase
{
    private readonly IFlowerBatchRepository _batches;
    private readonly IFlowerRepository _flowers;
    private readonly ISupplierRepository _suppliers;
    private readonly ISettingsRepository _settings;
    private readonly IClock _clock;

    private BatchItemViewModel? _selectedBatch;

    private FlowerOption? _newFlower;
    private SupplierOption? _newSupplier;
    private string _newQuantityText = string.Empty;
    private string _newArrivedOnText = string.Empty;
    private string _newPurchasePriceText = string.Empty;
    private string _newNote = string.Empty;

    private string _writeOffQuantityText = string.Empty;
    private string _writeOffReasonText = string.Empty;

    private string _newExpiresHint = string.Empty;
    private string _validationSummary = string.Empty;

    public BatchesViewModel(
        IFlowerBatchRepository batches,
        IFlowerRepository flowers,
        ISupplierRepository suppliers,
        ISettingsRepository settings,
        IClock clock)
    {
        _batches = batches;
        _flowers = flowers;
        _suppliers = suppliers;
        _settings = settings;
        _clock = clock;

        Batches = new ObservableCollection<BatchItemViewModel>();
        FlowerOptions = new ObservableCollection<FlowerOption>();
        SupplierOptions = new ObservableCollection<SupplierOption>();
        WriteOffs = new ObservableCollection<WriteOffItemViewModel>();

        AddCommand = new RelayCommand(Add);
        WriteOffCommand = new RelayCommand(WriteOff, () => SelectedBatch is not null);

        _newArrivedOnText = clock.Now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        Reload();
    }

    public ObservableCollection<BatchItemViewModel> Batches { get; }

    public ObservableCollection<FlowerOption> FlowerOptions { get; }

    public ObservableCollection<SupplierOption> SupplierOptions { get; }

    /// <summary>История списаний: выбранной партии или всех.</summary>
    public ObservableCollection<WriteOffItemViewModel> WriteOffs { get; }

    public BatchItemViewModel? SelectedBatch
    {
        get => _selectedBatch;
        set
        {
            if (SetProperty(ref _selectedBatch, value))
            {
                WriteOffCommand.RaiseCanExecuteChanged();
                ReloadWriteOffs();
            }
        }
    }

    public FlowerOption? NewFlower
    {
        get => _newFlower;
        set
        {
            if (SetProperty(ref _newFlower, value))
            {
                UpdateExpiresHint();
            }
        }
    }

    public SupplierOption? NewSupplier
    {
        get => _newSupplier;
        set => SetProperty(ref _newSupplier, value);
    }

    public string NewQuantityText
    {
        get => _newQuantityText;
        set => SetProperty(ref _newQuantityText, value);
    }

    public string NewArrivedOnText
    {
        get => _newArrivedOnText;
        set
        {
            if (SetProperty(ref _newArrivedOnText, value))
            {
                UpdateExpiresHint();
            }
        }
    }

    public string NewPurchasePriceText
    {
        get => _newPurchasePriceText;
        set => SetProperty(ref _newPurchasePriceText, value);
    }

    public string NewNote
    {
        get => _newNote;
        set => SetProperty(ref _newNote, value);
    }

    public string WriteOffQuantityText
    {
        get => _writeOffQuantityText;
        set => SetProperty(ref _writeOffQuantityText, value);
    }

    public string WriteOffReasonText
    {
        get => _writeOffReasonText;
        set => SetProperty(ref _writeOffReasonText, value);
    }

    /// <summary>Подсказка «Годен до …» для добавляемой партии.</summary>
    public string NewExpiresHint
    {
        get => _newExpiresHint;
        private set => SetProperty(ref _newExpiresHint, value);
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    public RelayCommand AddCommand { get; }

    public RelayCommand WriteOffCommand { get; }

    public void Reload()
    {
        long? selectedId = SelectedBatch?.Id;

        FlowerOptions.Clear();
        foreach (Flower flower in _flowers.ListAll())
        {
            FlowerOptions.Add(new FlowerOption(flower.Id, flower.Name, flower.ShelfLifeDays, flower.PriceKopecks));
        }

        if (NewFlower is null || !FlowerOptions.Any(o => o.Id == NewFlower.Id))
        {
            NewFlower = FlowerOptions.FirstOrDefault();
        }

        SupplierOptions.Clear();
        foreach (Supplier supplier in _suppliers.ListAll())
        {
            SupplierOptions.Add(new SupplierOption(supplier.Id, supplier.Name));
        }

        if (NewSupplier is null || !SupplierOptions.Any(o => o.Id == NewSupplier.Id))
        {
            NewSupplier = SupplierOptions.FirstOrDefault();
        }

        Dictionary<long, string> flowerNames = FlowerOptions.ToDictionary(o => o.Id, o => o.Name);
        Dictionary<long, string> supplierNames = SupplierOptions.ToDictionary(o => o.Id, o => o.Name);
        Dictionary<long, long> flowerPrices = FlowerOptions.ToDictionary(o => o.Id, o => o.PriceKopecks);

        ShelfPolicy policy = ShelfPolicy.From(_settings);
        DateOnly today = DateOnly.FromDateTime(_clock.Now);

        Batches.Clear();
        foreach (FlowerBatch batch in _batches.ListAll())
        {
            string flowerName = flowerNames.TryGetValue(batch.FlowerId, out string? foundFlower)
                ? foundFlower
                : "—";
            string supplierName = supplierNames.TryGetValue(batch.SupplierId, out string? foundSupplier)
                ? foundSupplier
                : "—";
            long? price = flowerPrices.TryGetValue(batch.FlowerId, out long foundPrice)
                ? foundPrice
                : null;

            BatchShelfState state = DiscountEngine.Evaluate(
                price ?? 0, batch.ExpiresOn, today, policy);
            string priceText = price is null || state.IsExpired
                ? "—"
                : MoneyText.Format(state.FinalPriceKopecks);

            Batches.Add(new BatchItemViewModel(
                batch.Id,
                flowerName,
                supplierName,
                batch.ArrivedOn,
                batch.ExpiresOn,
                state.DaysLeft,
                ShelfStatusText.For(state),
                batch.Quantity,
                batch.Remaining,
                batch.PurchasePriceKopecks,
                priceText,
                batch.Note));
        }

        SelectedBatch = selectedId is long id
            ? Batches.FirstOrDefault(b => b.Id == id)
            : null;
        ReloadWriteOffs();
        UpdateExpiresHint();
    }

    private void Add()
    {
        if (NewFlower is null)
        {
            ValidationSummary = "Выберите цветок.";
            return;
        }

        if (NewSupplier is null)
        {
            ValidationSummary = "Выберите поставщика.";
            return;
        }

        if (!int.TryParse(
                NewQuantityText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int quantity)
            || quantity <= 0)
        {
            ValidationSummary = "Количество — целое число больше нуля.";
            return;
        }

        if (!DateOnly.TryParseExact(
                NewArrivedOnText.Trim(),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly arrivedOn))
        {
            ValidationSummary = "Дата поступления — дд.мм.гггг, например 05.12.2026.";
            return;
        }

        if (!MoneyParser.TryParse(NewPurchasePriceText, out long price))
        {
            ValidationSummary = "Закупочная цена — число рублей, например 70,00.";
            return;
        }

        DateOnly expiresOn = ShelfLifeEngine.ExpiresOn(arrivedOn, NewFlower.ShelfLifeDays);

        try
        {
            _batches.Add(new FlowerBatch
            {
                FlowerId = NewFlower.Id,
                SupplierId = NewSupplier.Id,
                Quantity = quantity,
                Remaining = quantity,
                ArrivedOn = arrivedOn,
                ExpiresOn = expiresOn,
                PurchasePriceKopecks = price,
                Note = Normalize(NewNote),
            });
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ValidationSummary = ex.Message;
            return;
        }

        NewQuantityText = string.Empty;
        NewPurchasePriceText = string.Empty;
        NewNote = string.Empty;
        ValidationSummary = string.Empty;
        Reload();
    }

    private void WriteOff()
    {
        if (SelectedBatch is null)
        {
            ValidationSummary = "Выберите партию.";
            return;
        }

        if (!int.TryParse(
                WriteOffQuantityText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int quantity)
            || quantity <= 0)
        {
            ValidationSummary = "Количество — целое число больше нуля.";
            return;
        }

        if (quantity > SelectedBatch.Remaining)
        {
            ValidationSummary = $"Нельзя списать больше остатка (остаток {SelectedBatch.Remaining} шт.).";
            return;
        }

        string reason = WriteOffReasonText.Trim();
        if (reason.Length == 0)
        {
            ValidationSummary = "Укажите причину списания.";
            return;
        }

        try
        {
            _batches.WriteOff(
                SelectedBatch.Id, quantity, reason, DateOnly.FromDateTime(_clock.Now));
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ValidationSummary = ex.Message;
            return;
        }

        WriteOffQuantityText = string.Empty;
        WriteOffReasonText = string.Empty;
        ValidationSummary = string.Empty;
        Reload();
    }

    private void ReloadWriteOffs()
    {
        WriteOffs.Clear();
        IEnumerable<BatchWriteOff> source = _batches.ListWriteOffs(SelectedBatch?.Id);
        foreach (BatchWriteOff writeOff in source)
        {
            WriteOffs.Add(new WriteOffItemViewModel(writeOff.Date, writeOff.Quantity, writeOff.Reason));
        }
    }

    private void UpdateExpiresHint()
    {
        if (NewFlower is null
            || !DateOnly.TryParseExact(
                NewArrivedOnText.Trim(),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly arrivedOn))
        {
            NewExpiresHint = string.Empty;
            return;
        }

        DateOnly expiresOn = ShelfLifeEngine.ExpiresOn(arrivedOn, NewFlower.ShelfLifeDays);
        NewExpiresHint = $"Годен до: {expiresOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)} "
            + $"(срок хранения — {NewFlower.ShelfLifeDays} дн.)";
    }

    private static string? Normalize(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public sealed record FlowerOption(long Id, string Name, int ShelfLifeDays, long PriceKopecks);

    public sealed record SupplierOption(long Id, string Name);

    public sealed record BatchItemViewModel(
        long Id,
        string FlowerName,
        string SupplierName,
        DateOnly ArrivedOn,
        DateOnly ExpiresOn,
        int DaysLeft,
        string StatusText,
        int Quantity,
        int Remaining,
        long PurchasePriceKopecks,
        string PriceText,
        string? Note)
    {
        public string ArrivedText => ArrivedOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public string ExpiresText => ExpiresOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public string PurchasePriceText => MoneyText.Format(PurchasePriceKopecks);

        public string RemainingText => Remaining == 0 ? "0 (закончилась)" : Remaining.ToString(CultureInfo.InvariantCulture);

        public string NoteText => string.IsNullOrWhiteSpace(Note) ? "—" : Note;
    }

    public sealed record WriteOffItemViewModel(DateOnly Date, int Quantity, string Reason)
    {
        public string DateText => Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
    }
}
