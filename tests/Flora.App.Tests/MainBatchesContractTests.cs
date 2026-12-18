using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт MainViewModel шага 4: ShowBatchesCommand, перечитывание
/// партий после любого Show* и фильтр Remaining > 0 на главном окне.
/// </summary>
public class MainBatchesContractTests
{
    [Fact]
    public void AllShowCommands_AfterDialog_ReloadBatchesIntoMainWindow()
    {
        var bouquets = new FakeBouquetRepository();
        var batches = new FakeFlowerBatchRepository();
        var flowers = new FakeFlowerRepository();
        int nextId = 0;
        var dialogs = new ScriptedDialogService(() =>
        {
            nextId++;
            flowers.Flowers.Add(new Flower
            {
                Id = nextId,
                Name = $"Цветок {nextId}",
                PriceKopecks = 100_00,
                ShelfLifeDays = 5,
            });
            batches.Batches.Add(new FlowerBatch
            {
                Id = nextId,
                FlowerId = nextId,
                SupplierId = 1,
                Quantity = 10,
                Remaining = 10,
                ArrivedOn = new DateOnly(2026, 12, 18),
                ExpiresOn = new DateOnly(2026, 12, 22),
                PurchasePriceKopecks = 50_00,
            });
        });
        var viewModel = new MainViewModel(
            bouquets, batches, flowers, new FakeSettingsRepository(), new FakeClock(), dialogs);
        Assert.Empty(viewModel.Batches);

        Assert.True(viewModel.ShowFlowersCommand.CanExecute(null));
        Assert.True(viewModel.ShowSuppliersCommand.CanExecute(null));
        Assert.True(viewModel.ShowPackagingCommand.CanExecute(null));
        Assert.True(viewModel.ShowClientsCommand.CanExecute(null));
        Assert.True(viewModel.ShowBatchesCommand.CanExecute(null));

        viewModel.ShowFlowersCommand.Execute(null);
        Assert.Single(viewModel.Batches);
        Assert.Equal(1, dialogs.FlowersShown);

        viewModel.ShowSuppliersCommand.Execute(null);
        Assert.Equal(2, viewModel.Batches.Count);
        Assert.Equal(1, dialogs.SuppliersShown);

        viewModel.ShowPackagingCommand.Execute(null);
        Assert.Equal(3, viewModel.Batches.Count);
        Assert.Equal(1, dialogs.PackagingShown);

        viewModel.ShowClientsCommand.Execute(null);
        Assert.Equal(4, viewModel.Batches.Count);
        Assert.Equal(1, dialogs.ClientsShown);

        viewModel.ShowBatchesCommand.Execute(null);
        Assert.Equal(5, viewModel.Batches.Count);
        Assert.Equal(1, dialogs.BatchesShown);
        Assert.Equal("Букетов: 0, партий с остатком: 5", viewModel.StatusText);
    }

    [Fact]
    public void ShowBatchesCommand_ReloadsAndExcludesZeroRemainingBatches()
    {
        var bouquets = new FakeBouquetRepository();
        var batches = new FakeFlowerBatchRepository();
        var flowers = new FakeFlowerRepository();
        flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        batches.Batches.Add(new FlowerBatch
        {
            Id = 1,
            FlowerId = 1,
            SupplierId = 1,
            Quantity = 10,
            Remaining = 5,
            ArrivedOn = new DateOnly(2026, 12, 18),
            ExpiresOn = new DateOnly(2026, 12, 24),
            PurchasePriceKopecks = 70_00,
        });
        var dialogs = new ScriptedDialogService(() =>
        {
            // В диалоге списали первую партию до нуля и добавили вторую.
            batches.Batches[0].Remaining = 0;
            batches.Batches.Add(new FlowerBatch
            {
                Id = 2,
                FlowerId = 1,
                SupplierId = 1,
                Quantity = 10,
                Remaining = 7,
                ArrivedOn = new DateOnly(2026, 12, 18),
                ExpiresOn = new DateOnly(2026, 12, 24),
                PurchasePriceKopecks = 70_00,
            });
        });
        var viewModel = new MainViewModel(
            bouquets, batches, flowers, new FakeSettingsRepository(), new FakeClock(), dialogs);
        Assert.Single(viewModel.Batches);
        Assert.Equal(5, viewModel.Batches[0].Remaining);

        viewModel.ShowBatchesCommand.Execute(null);

        Assert.Equal(1, dialogs.BatchesShown);
        Assert.Single(viewModel.Batches);
        Assert.Equal(7, viewModel.Batches[0].Remaining);
        Assert.Equal("Роза", viewModel.Batches[0].FlowerName);
        Assert.True(viewModel.HasBatches);
        Assert.False(viewModel.NoBatches);
        Assert.Equal("Букетов: 0, партий с остатком: 1", viewModel.StatusText);
    }

    private sealed class ScriptedDialogService : IDialogService
    {
        private readonly Action _onShow;

        public ScriptedDialogService(Action onShow) => _onShow = onShow;

        public int FlowersShown { get; private set; }

        public int SuppliersShown { get; private set; }

        public int PackagingShown { get; private set; }

        public int ClientsShown { get; private set; }

        public int BatchesShown { get; private set; }

        public int BouquetsShown { get; private set; }

        public int BuilderShown { get; private set; }

        public int OrdersShown { get; private set; }

        public int ReportsShown { get; private set; }

        public int SettingsShown { get; private set; }

        public void ShowFlowers()
        {
            FlowersShown++;
            _onShow();
        }

        public void ShowSuppliers()
        {
            SuppliersShown++;
            _onShow();
        }

        public void ShowPackaging()
        {
            PackagingShown++;
            _onShow();
        }

        public void ShowClients()
        {
            ClientsShown++;
            _onShow();
        }

        public void ShowBatches()
        {
            BatchesShown++;
            _onShow();
        }

        public void ShowBouquets()
        {
            BouquetsShown++;
            _onShow();
        }

        public void ShowBuilder()
        {
            BuilderShown++;
            _onShow();
        }

        public void ShowOrders()
        {
            OrdersShown++;
            _onShow();
        }

        public void ShowReports()
        {
            ReportsShown++;
            _onShow();
        }

        public void ShowSettings()
        {
            SettingsShown++;
            _onShow();
        }

        public bool Confirm(string message) => true;
    }
}
