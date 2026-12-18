using System.Collections.ObjectModel;
using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Flora.Core.Time;

namespace Flora.App.Presentation;

/// <summary>
/// Каталог букетов: готовые (цена вручную или по составу) и в сборке
/// (цена считается по текущим остаткам с учётом уценки). Состав —
/// строки «цветок — количество»; упаковка необязательна. Норматив
/// расчёта — docs/specs/finance-rules.md, раздел 6.
/// </summary>
public sealed class BouquetsViewModel : ViewModelBase
{
    private readonly IBouquetRepository _bouquets;
    private readonly IFlowerRepository _flowers;
    private readonly IPackagingRepository _packaging;
    private readonly IFlowerBatchRepository _batches;
    private readonly ISettingsRepository _settings;
    private readonly IClock _clock;

    private Dictionary<long, long> _flowerPrices = new();
    private IReadOnlyList<StockOffer> _offers = Array.Empty<StockOffer>();

    private BouquetItemViewModel? _selectedBouquet;
    private string _editName = string.Empty;
    private KindOption _editKind;
    private PackagingOption? _editPackaging;
    private string _editPriceText = string.Empty;
    private string _editNote = string.Empty;
    private string _priceHint = string.Empty;

    private FlowerOption? _newCompositionFlower;
    private string _newCompositionQuantityText = "1";
    private CompositionLineViewModel? _selectedCompositionLine;
    private string _validationSummary = string.Empty;

    public BouquetsViewModel(
        IBouquetRepository bouquets,
        IFlowerRepository flowers,
        IPackagingRepository packaging,
        IFlowerBatchRepository batches,
        ISettingsRepository settings,
        IClock clock)
    {
        _bouquets = bouquets;
        _flowers = flowers;
        _packaging = packaging;
        _batches = batches;
        _settings = settings;
        _clock = clock;

        Bouquets = new ObservableCollection<BouquetItemViewModel>();
        KindOptions = new ObservableCollection<KindOption>
        {
            new(BouquetKind.Ready, "готовый"),
            new(BouquetKind.Custom, "в сборке"),
        };
        _editKind = KindOptions[0];
        PackagingOptions = new ObservableCollection<PackagingOption>();
        FlowerOptions = new ObservableCollection<FlowerOption>();
        Composition = new ObservableCollection<CompositionLineViewModel>();

        NewCommand = new RelayCommand(ResetForm);
        AddCommand = new RelayCommand(Add);
        SaveChangesCommand = new RelayCommand(SaveChanges, () => SelectedBouquet is not null);
        DeleteCommand = new RelayCommand(Delete, () => SelectedBouquet is not null);
        AddCompositionLineCommand = new RelayCommand(AddCompositionLine);
        RemoveCompositionLineCommand = new RelayCommand(
            RemoveCompositionLine, () => SelectedCompositionLine is not null);
        CalcByCompositionCommand = new RelayCommand(CalcByComposition);

        Reload();
    }

    public ObservableCollection<BouquetItemViewModel> Bouquets { get; }

    public ObservableCollection<KindOption> KindOptions { get; }

    /// <summary>Упаковка для выбора: первая позиция — «без упаковки».</summary>
    public ObservableCollection<PackagingOption> PackagingOptions { get; }

    public ObservableCollection<FlowerOption> FlowerOptions { get; }

    /// <summary>Состав редактируемого букета (нового или выбранного).</summary>
    public ObservableCollection<CompositionLineViewModel> Composition { get; }

    public BouquetItemViewModel? SelectedBouquet
    {
        get => _selectedBouquet;
        set
        {
            if (SetProperty(ref _selectedBouquet, value))
            {
                LoadSelectedIntoForm(value);
                SaveChangesCommand.RaiseCanExecuteChanged();
                DeleteCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string EditName
    {
        get => _editName;
        set => SetProperty(ref _editName, value);
    }

    public KindOption EditKind
    {
        get => _editKind;
        set
        {
            if (SetProperty(ref _editKind, value))
            {
                RaisePropertyChanged(nameof(IsPriceEditable));
                UpdatePriceHint();
            }
        }
    }

    public PackagingOption? EditPackaging
    {
        get => _editPackaging;
        set
        {
            if (SetProperty(ref _editPackaging, value))
            {
                UpdatePriceHint();
            }
        }
    }

    public string EditPriceText
    {
        get => _editPriceText;
        set => SetProperty(ref _editPriceText, value);
    }

    public string EditNote
    {
        get => _editNote;
        set => SetProperty(ref _editNote, value);
    }

    /// <summary>Поле цены доступно только у готового букета.</summary>
    public bool IsPriceEditable => EditKind.Kind == BouquetKind.Ready;

    public FlowerOption? NewCompositionFlower
    {
        get => _newCompositionFlower;
        set => SetProperty(ref _newCompositionFlower, value);
    }

    public string NewCompositionQuantityText
    {
        get => _newCompositionQuantityText;
        set => SetProperty(ref _newCompositionQuantityText, value);
    }

    public CompositionLineViewModel? SelectedCompositionLine
    {
        get => _selectedCompositionLine;
        set
        {
            if (SetProperty(ref _selectedCompositionLine, value))
            {
                RemoveCompositionLineCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Подсказка расчёта: «По составу: …» у готового, «По остаткам: …» у сборки.</summary>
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

    public RelayCommand NewCommand { get; }

    public RelayCommand AddCommand { get; }

    public RelayCommand SaveChangesCommand { get; }

    public RelayCommand DeleteCommand { get; }

    public RelayCommand AddCompositionLineCommand { get; }

    public RelayCommand RemoveCompositionLineCommand { get; }

    public RelayCommand CalcByCompositionCommand { get; }

    public void Reload()
    {
        long? selectedId = SelectedBouquet?.Id;

        FlowerOptions.Clear();
        foreach (Flower flower in _flowers.ListAll())
        {
            FlowerOptions.Add(new FlowerOption(flower.Id, flower.Name, flower.PriceKopecks));
        }

        _flowerPrices = FlowerOptions.ToDictionary(f => f.Id, f => f.PriceKopecks);
        if (NewCompositionFlower is null || !FlowerOptions.Any(f => f.Id == NewCompositionFlower.Id))
        {
            NewCompositionFlower = FlowerOptions.FirstOrDefault();
        }

        PackagingOptions.Clear();
        PackagingOptions.Add(new PackagingOption(null, "— без упаковки —", 0));
        foreach (Packaging packaging in _packaging.ListAll())
        {
            PackagingOptions.Add(new PackagingOption(packaging.Id, packaging.Name, packaging.PriceKopecks));
        }

        if (EditPackaging is null || !PackagingOptions.Any(p => p.Id == EditPackaging.Id))
        {
            EditPackaging = PackagingOptions[0];
        }

        Dictionary<long, Flower> flowers = _flowers.ListAll().ToDictionary(f => f.Id);
        ShelfPolicy policy = ShelfPolicy.From(_settings);
        DateOnly today = DateOnly.FromDateTime(_clock.Now);
        _offers = BouquetPriceEngine.BuildOffers(_batches.ListAll(), flowers, today, policy);

        Bouquets.Clear();
        foreach (Bouquet bouquet in _bouquets.ListAll())
        {
            long packagingPrice = PackagingPrice(bouquet);
            long? price = bouquet.Kind == BouquetKind.Ready
                ? bouquet.PriceKopecks
                : bouquet.Items.Count == 0
                    ? null
                    : BouquetPriceEngine.CustomPriceKopecks(
                        bouquet.Items.Select(i => new BouquetLine(i.FlowerId, i.Quantity)).ToList(),
                        _offers,
                        packagingPrice);
            string compositionText = bouquet.Items.Count == 0
                ? "—"
                : string.Join(", ", bouquet.Items.Select(i =>
                    $"{FlowerOptions.FirstOrDefault(f => f.Id == i.FlowerId)?.Name ?? i.Flower?.Name ?? "?"} ×{i.Quantity}"));
            string packagingName = PackagingName(bouquet);
            Bouquets.Add(new BouquetItemViewModel(
                bouquet.Id,
                bouquet.Name,
                bouquet.Kind,
                bouquet.Kind == BouquetKind.Ready ? "готовый" : "в сборке",
                compositionText,
                packagingName,
                price is long p ? MoneyText.Format(p) : "—",
                string.IsNullOrWhiteSpace(bouquet.Note) ? "—" : bouquet.Note));
        }

        if (selectedId is long id)
        {
            SelectedBouquet = Bouquets.FirstOrDefault(b => b.Id == id);
        }

        UpdatePriceHint();
    }

    private void ResetForm()
    {
        if (SelectedBouquet is not null)
        {
            SelectedBouquet = null;
        }
        else
        {
            ClearForm();
            UpdatePriceHint();
        }
    }

    private void ClearForm()
    {
        EditName = string.Empty;
        EditKind = KindOptions[0];
        EditPackaging = PackagingOptions.FirstOrDefault();
        EditPriceText = string.Empty;
        EditNote = string.Empty;
        Composition.Clear();
        SelectedCompositionLine = null;
        NewCompositionQuantityText = "1";
    }

    private void LoadSelectedIntoForm(BouquetItemViewModel? value)
    {
        if (value is null)
        {
            ClearForm();
            UpdatePriceHint();
            return;
        }

        Bouquet? bouquet = _bouquets.GetById(value.Id);
        if (bouquet is null)
        {
            ClearForm();
            UpdatePriceHint();
            return;
        }

        EditName = bouquet.Name;
        EditKind = KindOptions.FirstOrDefault(k => k.Kind == bouquet.Kind) ?? KindOptions[0];
        EditPackaging = PackagingOptions.FirstOrDefault(
                p => p.Id == (bouquet.PackagingId ?? bouquet.Packaging?.Id))
            ?? PackagingOptions.FirstOrDefault();
        EditPriceText = bouquet.Kind == BouquetKind.Ready && bouquet.PriceKopecks is long price
            ? MoneyText.FormatForEdit(price)
            : string.Empty;
        EditNote = bouquet.Note ?? string.Empty;

        Composition.Clear();
        foreach (BouquetItem item in bouquet.Items)
        {
            string name = FlowerOptions.FirstOrDefault(f => f.Id == item.FlowerId)?.Name
                ?? item.Flower?.Name
                ?? "—";
            Composition.Add(new CompositionLineViewModel(item.FlowerId, name, item.Quantity));
        }

        SelectedCompositionLine = null;
        UpdatePriceHint();
    }

    private void Add()
    {
        if (!TryBuildBouquet(0, out Bouquet? bouquet))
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

        ValidationSummary = string.Empty;
        ResetForm();
        Reload();
    }

    private void SaveChanges()
    {
        if (SelectedBouquet is null)
        {
            return;
        }

        if (!TryBuildBouquet(SelectedBouquet.Id, out Bouquet? bouquet))
        {
            return;
        }

        long id = SelectedBouquet.Id;
        try
        {
            _bouquets.Update(bouquet!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            ValidationSummary = ex.Message;
            return;
        }

        ValidationSummary = string.Empty;
        Reload();
        SelectedBouquet = Bouquets.FirstOrDefault(b => b.Id == id);
    }

    private void Delete()
    {
        if (SelectedBouquet is null)
        {
            return;
        }

        DeleteResult result = _bouquets.Delete(SelectedBouquet.Id);
        switch (result.Outcome)
        {
            case DeleteOutcome.Deleted:
                ValidationSummary = string.Empty;
                Reload();
                SelectedBouquet = null;
                break;
            case DeleteOutcome.InUse:
                ValidationSummary = $"Удаление запрещено: {result.Reason}.";
                break;
            default:
                ValidationSummary = "Букет уже удалён.";
                Reload();
                SelectedBouquet = null;
                break;
        }
    }

    private void AddCompositionLine()
    {
        if (NewCompositionFlower is null)
        {
            ValidationSummary = "Выберите цветок для состава.";
            return;
        }

        if (!int.TryParse(
                NewCompositionQuantityText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int quantity)
            || quantity <= 0)
        {
            ValidationSummary = "Количество — целое число больше нуля.";
            return;
        }

        if (Composition.Any(c => c.FlowerId == NewCompositionFlower.Id))
        {
            ValidationSummary = $"Цветок «{NewCompositionFlower.Name}» уже есть в составе — уберите строку и добавьте заново.";
            return;
        }

        var line = new CompositionLineViewModel(
            NewCompositionFlower.Id, NewCompositionFlower.Name, quantity);
        Composition.Add(line);
        SelectedCompositionLine = line;
        NewCompositionQuantityText = "1";
        ValidationSummary = string.Empty;
        UpdatePriceHint();
    }

    private void RemoveCompositionLine()
    {
        if (SelectedCompositionLine is null)
        {
            return;
        }

        Composition.Remove(SelectedCompositionLine);
        SelectedCompositionLine = null;
        ValidationSummary = string.Empty;
        UpdatePriceHint();
    }

    private void CalcByComposition()
    {
        if (EditKind.Kind != BouquetKind.Ready)
        {
            ValidationSummary = "Цена по составу — только для готового букета.";
            return;
        }

        if (Composition.Count == 0)
        {
            ValidationSummary = "Состав пуст — добавьте цветы.";
            return;
        }

        long price = BouquetPriceEngine.CompositionPriceKopecks(
            Lines(), _flowerPrices, PackagingPrice());
        EditPriceText = MoneyText.FormatForEdit(price);
        ValidationSummary = string.Empty;
        UpdatePriceHint();
    }

    private bool TryBuildBouquet(long id, out Bouquet? bouquet)
    {
        bouquet = null;
        string name = EditName.Trim();
        if (name.Length == 0)
        {
            ValidationSummary = "Введите название букета.";
            return false;
        }

        if (_bouquets.ListAll().Any(b =>
                b.Id != id && string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            ValidationSummary = $"Букет «{name}» уже есть в каталоге.";
            return false;
        }

        if (Composition.Count == 0)
        {
            ValidationSummary = "Добавьте хотя бы один цветок в состав.";
            return false;
        }

        long? price = null;
        if (EditKind.Kind == BouquetKind.Ready)
        {
            if (!MoneyParser.TryParse(EditPriceText, out long parsed))
            {
                ValidationSummary = "Цена — число рублей, например 2 500,00.";
                return false;
            }

            price = parsed;
        }

        bouquet = new Bouquet
        {
            Id = id,
            Name = name,
            Kind = EditKind.Kind,
            PackagingId = EditPackaging?.Id,
            PriceKopecks = price,
            Note = Normalize(EditNote),
            Items = Composition
                .Select(c => new BouquetItem { FlowerId = c.FlowerId, Quantity = c.Quantity })
                .ToList(),
        };
        return true;
    }

    private void UpdatePriceHint()
    {
        if (Composition.Count == 0)
        {
            PriceHint = "Состав не задан.";
            return;
        }

        List<BouquetLine> lines = Lines();
        long packagingPrice = PackagingPrice();
        if (EditKind.Kind == BouquetKind.Ready)
        {
            if (!lines.All(l => _flowerPrices.ContainsKey(l.FlowerId)))
            {
                PriceHint = "По составу: —";
                return;
            }

            long price = BouquetPriceEngine.CompositionPriceKopecks(lines, _flowerPrices, packagingPrice);
            PriceHint = $"По составу: {MoneyText.Format(price)}";
        }
        else
        {
            long? price = BouquetPriceEngine.CustomPriceKopecks(lines, _offers, packagingPrice);
            PriceHint = price is null
                ? "По остаткам: не хватает цветов."
                : $"По остаткам: {MoneyText.Format(price.Value)}";
        }
    }

    private List<BouquetLine> Lines() =>
        Composition.Select(c => new BouquetLine(c.FlowerId, c.Quantity)).ToList();

    private long PackagingPrice() => EditPackaging?.PriceKopecks ?? 0;

    /// <summary>Цена упаковки букета: по справочнику упаковок или из навигации.</summary>
    private long PackagingPrice(Bouquet bouquet) =>
        bouquet.PackagingId is long id
            ? PackagingOptions.FirstOrDefault(p => p.Id == id)?.PriceKopecks
                ?? bouquet.Packaging?.PriceKopecks
                ?? 0
            : bouquet.Packaging?.PriceKopecks ?? 0;

    private string PackagingName(Bouquet bouquet)
    {
        if (bouquet.PackagingId is long id)
        {
            string? fromDirectory = PackagingOptions.FirstOrDefault(p => p.Id == id)?.Name;
            if (fromDirectory is not null)
            {
                return fromDirectory;
            }
        }

        return bouquet.Packaging?.Name ?? "—";
    }

    private static string? Normalize(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    public sealed record KindOption(BouquetKind Kind, string Label);

    public sealed record PackagingOption(long? Id, string Name, long PriceKopecks);

    public sealed record FlowerOption(long Id, string Name, long PriceKopecks);

    public sealed record CompositionLineViewModel(long FlowerId, string FlowerName, int Quantity);

    public sealed record BouquetItemViewModel(
        long Id,
        string Name,
        BouquetKind Kind,
        string KindText,
        string CompositionText,
        string PackagingText,
        string PriceText,
        string NoteText);
}
