using System.Collections.ObjectModel;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Flora.Core.Time;

namespace Flora.App.Presentation;

/// <summary>
/// Главное окно: каталог букетов (готовые и в сборке) и панель сроков
/// (партии с остатком: дней до завядания, статус, уценка, цена со скидкой).
/// Логика — здесь, окно только показывает данные через привязки.
/// Конструктор и заказы появятся на шагах 6–8.
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly IBouquetRepository _bouquets;
    private readonly IFlowerBatchRepository _batches;
    private readonly IFlowerRepository _flowers;
    private readonly ISettingsRepository _settings;
    private readonly IClock _clock;
    private readonly IDialogService _dialogs;
    private string _statusText = string.Empty;
    private string _shelfSummary = string.Empty;
    private int _expiringSoonCount;
    private int _discountedCount;
    private int _expiredCount;

    public MainViewModel(
        IBouquetRepository bouquets,
        IFlowerBatchRepository batches,
        IFlowerRepository flowers,
        ISettingsRepository settings,
        IClock clock,
        IDialogService dialogs)
    {
        _bouquets = bouquets;
        _batches = batches;
        _flowers = flowers;
        _settings = settings;
        _clock = clock;
        _dialogs = dialogs;
        RefreshCommand = new RelayCommand(Reload);
        ShowFlowersCommand = new RelayCommand(() => { _dialogs.ShowFlowers(); Reload(); });
        ShowSuppliersCommand = new RelayCommand(() => { _dialogs.ShowSuppliers(); Reload(); });
        ShowPackagingCommand = new RelayCommand(() => { _dialogs.ShowPackaging(); Reload(); });
        ShowClientsCommand = new RelayCommand(() => { _dialogs.ShowClients(); Reload(); });
        ShowBatchesCommand = new RelayCommand(() => { _dialogs.ShowBatches(); Reload(); });
        ShowBouquetsCommand = new RelayCommand(() => { _dialogs.ShowBouquets(); Reload(); });
        ShowBuilderCommand = new RelayCommand(() => { _dialogs.ShowBuilder(); Reload(); });
        ShowOrdersCommand = new RelayCommand(() => { _dialogs.ShowOrders(); Reload(); });
        ShowReportsCommand = new RelayCommand(() => { _dialogs.ShowReports(); Reload(); });
        ShowSettingsCommand = new RelayCommand(() => { _dialogs.ShowSettings(); Reload(); });
        Reload();
    }

    /// <summary>Каталог букетов.</summary>
    public ObservableCollection<BouquetRowViewModel> Bouquets { get; } = new();

    /// <summary>Партии цветов с ненулевым остатком — панель сроков.</summary>
    public ObservableCollection<BatchRowViewModel> Batches { get; } = new();

    /// <summary>Обновить данные из хранилища.</summary>
    public RelayCommand RefreshCommand { get; }

    /// <summary>Открыть справочник цветов.</summary>
    public RelayCommand ShowFlowersCommand { get; }

    /// <summary>Открыть справочник поставщиков.</summary>
    public RelayCommand ShowSuppliersCommand { get; }

    /// <summary>Открыть справочник упаковки.</summary>
    public RelayCommand ShowPackagingCommand { get; }

    /// <summary>Открыть справочник клиентов.</summary>
    public RelayCommand ShowClientsCommand { get; }

    /// <summary>Открыть окно поступлений (партии, остатки, списание).</summary>
    public RelayCommand ShowBatchesCommand { get; }

    /// <summary>Открыть каталог букетов (готовые и в сборке, состав, цена).</summary>
    public RelayCommand ShowBouquetsCommand { get; }

    /// <summary>Открыть конструктор букета из остатков.</summary>
    public RelayCommand ShowBuilderCommand { get; }

    /// <summary>Открыть окно заказов (клиент, букет, срок, статус, доставка).</summary>
    public RelayCommand ShowOrdersCommand { get; }

    /// <summary>Открыть отчёты (сроки, остатки, продажи за период).</summary>
    public RelayCommand ShowReportsCommand { get; }

    /// <summary>Открыть настройки (пороги сроков и уценки, удаление данных).</summary>
    public RelayCommand ShowSettingsCommand { get; }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>Партий со статусом «скоро завянет» (без уценки).</summary>
    public int ExpiringSoonCount
    {
        get => _expiringSoonCount;
        private set => SetProperty(ref _expiringSoonCount, value);
    }

    /// <summary>Партий с уценкой.</summary>
    public int DiscountedCount
    {
        get => _discountedCount;
        private set => SetProperty(ref _discountedCount, value);
    }

    /// <summary>Партий, у которых срок вышел («завял»).</summary>
    public int ExpiredCount
    {
        get => _expiredCount;
        private set => SetProperty(ref _expiredCount, value);
    }

    /// <summary>Сводка панели сроков: «Скоро завянут: N, уценены: K, завяли: E»; пусто без партий.</summary>
    public string ShelfSummary
    {
        get => _shelfSummary;
        private set => SetProperty(ref _shelfSummary, value);
    }

    public bool HasBouquets => Bouquets.Count > 0;

    public bool NoBouquets => !HasBouquets;

    public bool HasBatches => Batches.Count > 0;

    public bool NoBatches => !HasBatches;

    /// <summary>Перечитывает каталог, сроки и уценку из хранилища.</summary>
    public void Reload()
    {
        Dictionary<long, Flower> flowers = _flowers.ListAll().ToDictionary(f => f.Id);
        ShelfPolicy policy = ShelfPolicy.From(_settings);
        DateOnly today = DateOnly.FromDateTime(_clock.Now);
        IReadOnlyList<StockOffer> offers = BouquetPriceEngine.BuildOffers(
            _batches.ListAll(), flowers, today, policy);

        Bouquets.Clear();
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
            Bouquets.Add(new BouquetRowViewModel(bouquet, price));
        }

        Batches.Clear();
        foreach (FlowerBatch batch in _batches.ListAll().Where(b => b.Remaining > 0))
        {
            Flower? flower = flowers.GetValueOrDefault(batch.FlowerId);
            Batches.Add(new BatchRowViewModel(
                batch,
                flower?.Name ?? "—",
                flower?.PriceKopecks,
                today,
                policy));
        }

        RaisePropertyChanged(nameof(HasBouquets));
        RaisePropertyChanged(nameof(NoBouquets));
        RaisePropertyChanged(nameof(HasBatches));
        RaisePropertyChanged(nameof(NoBatches));

        ExpiringSoonCount = Batches.Count(b => b.Status == ShelfStatus.ExpiringSoon);
        DiscountedCount = Batches.Count(b => b.Status == ShelfStatus.Discounted);
        ExpiredCount = Batches.Count(b => b.Status == ShelfStatus.Expired);
        ShelfSummary = Batches.Count == 0
            ? string.Empty
            : $"Скоро завянут: {ExpiringSoonCount}, уценены: {DiscountedCount}, завяли: {ExpiredCount}";
        StatusText = $"Букетов: {Bouquets.Count}, партий с остатком: {Batches.Count}";
    }
}
