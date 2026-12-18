using System.Collections.ObjectModel;
using Flora.Core.Data;
using Flora.Core.Domain;

namespace Flora.App.Presentation;

/// <summary>
/// Главное окно: каталог букетов (готовые и в сборке) и панель сроков
/// (партии с остатком). Логика — здесь, окно только показывает данные
/// через привязки. Расчёт сроков и уценка появятся на шаге 5,
/// конструктор и заказы — на шагах 6–8.
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly IBouquetRepository _bouquets;
    private readonly IFlowerBatchRepository _batches;
    private readonly IFlowerRepository _flowers;
    private readonly IDialogService _dialogs;
    private string _statusText = string.Empty;

    public MainViewModel(
        IBouquetRepository bouquets,
        IFlowerBatchRepository batches,
        IFlowerRepository flowers,
        IDialogService dialogs)
    {
        _bouquets = bouquets;
        _batches = batches;
        _flowers = flowers;
        _dialogs = dialogs;
        RefreshCommand = new RelayCommand(Reload);
        ShowFlowersCommand = new RelayCommand(() => { _dialogs.ShowFlowers(); Reload(); });
        ShowSuppliersCommand = new RelayCommand(() => { _dialogs.ShowSuppliers(); Reload(); });
        ShowPackagingCommand = new RelayCommand(() => { _dialogs.ShowPackaging(); Reload(); });
        ShowClientsCommand = new RelayCommand(() => { _dialogs.ShowClients(); Reload(); });
        ShowBatchesCommand = new RelayCommand(() => { _dialogs.ShowBatches(); Reload(); });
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

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool HasBouquets => Bouquets.Count > 0;

    public bool NoBouquets => !HasBouquets;

    public bool HasBatches => Batches.Count > 0;

    public bool NoBatches => !HasBatches;

    /// <summary>Перечитывает каталог и сроки из хранилища.</summary>
    public void Reload()
    {
        Dictionary<long, string> flowerNames = _flowers.ListAll().ToDictionary(f => f.Id, f => f.Name);

        Bouquets.Clear();
        foreach (Bouquet bouquet in _bouquets.ListAll())
        {
            Bouquets.Add(new BouquetRowViewModel(bouquet));
        }

        Batches.Clear();
        foreach (FlowerBatch batch in _batches.ListAll().Where(b => b.Remaining > 0))
        {
            string name = flowerNames.TryGetValue(batch.FlowerId, out string? found) ? found : "—";
            Batches.Add(new BatchRowViewModel(batch, name));
        }

        RaisePropertyChanged(nameof(HasBouquets));
        RaisePropertyChanged(nameof(NoBouquets));
        RaisePropertyChanged(nameof(HasBatches));
        RaisePropertyChanged(nameof(NoBatches));
        StatusText = $"Букетов: {Bouquets.Count}, партий с остатком: {Batches.Count}";
    }
}
