using System.Windows;
using Flora.App.Presentation;
using Flora.Core.Data;
using Flora.Core.Time;

namespace Flora.App;

/// <summary>
/// WPF-реализация сервиса диалогов: открывает окна справочников
/// и поступлений. Модели представления знают только интерфейс, поэтому
/// в тестах сервис подменяется фейком.
/// </summary>
public sealed class WpfDialogService : IDialogService
{
    private readonly IFlowerRepository _flowers;
    private readonly ISupplierRepository _suppliers;
    private readonly IPackagingRepository _packaging;
    private readonly IClientRepository _clients;
    private readonly IFlowerBatchRepository _batches;
    private readonly IBouquetRepository _bouquets;
    private readonly IOrderRepository _orders;
    private readonly IDataResetRepository _dataReset;
    private readonly ISettingsRepository _settings;
    private readonly IClock _clock;

    public WpfDialogService(
        IFlowerRepository flowers,
        ISupplierRepository suppliers,
        IPackagingRepository packaging,
        IClientRepository clients,
        IFlowerBatchRepository batches,
        IBouquetRepository bouquets,
        IOrderRepository orders,
        IDataResetRepository dataReset,
        ISettingsRepository settings,
        IClock clock)
    {
        _flowers = flowers;
        _suppliers = suppliers;
        _packaging = packaging;
        _clients = clients;
        _batches = batches;
        _bouquets = bouquets;
        _orders = orders;
        _dataReset = dataReset;
        _settings = settings;
        _clock = clock;
    }

    public void ShowFlowers()
    {
        var window = new FlowersWindow(new FlowersViewModel(_flowers))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowSuppliers()
    {
        var window = new SuppliersWindow(new SuppliersViewModel(_suppliers))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowPackaging()
    {
        var window = new PackagingWindow(new PackagingViewModel(_packaging, _suppliers))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowClients()
    {
        var window = new ClientsWindow(new ClientsViewModel(_clients))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowBatches()
    {
        var window = new BatchesWindow(new BatchesViewModel(_batches, _flowers, _suppliers, _settings, _clock))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowBouquets()
    {
        var window = new BouquetsWindow(
            new BouquetsViewModel(_bouquets, _flowers, _packaging, _batches, _settings, _clock))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowBuilder()
    {
        var window = new BuilderWindow(
            new BuilderViewModel(
                _flowers, _packaging, _bouquets, _batches, _clients, _orders, _settings, _clock))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowOrders()
    {
        var window = new OrdersWindow(
            new OrdersViewModel(_orders, _clients, _bouquets, _batches, _flowers, _settings, _clock))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowReports()
    {
        var window = new ReportsWindow(
            new ReportsViewModel(_batches, _flowers, _orders, _settings, _clock))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public void ShowSettings()
    {
        var window = new SettingsWindow(new SettingsViewModel(_settings, _dataReset, this))
        {
            Owner = Application.Current?.MainWindow,
        };
        window.ShowDialog();
    }

    public bool Confirm(string message) =>
        MessageBox.Show(
            message,
            "Флора",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question) == MessageBoxResult.Yes;
}
