using Flora.App.Presentation;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт команд диалогов главного окна: каждая вызывает свой метод
/// IDialogService ровно один раз и всегда доступна.
/// </summary>
public class MainDialogsContractTests
{
    [Fact]
    public void ShowCommands_CallDialogServiceOnceEach_AndCanExecuteIsTrue()
    {
        var bouquets = new FakeBouquetRepository();
        var batches = new FakeFlowerBatchRepository();
        var flowers = new FakeFlowerRepository();
        var dialogs = new FakeDialogService();
        var viewModel = new MainViewModel(
            bouquets, batches, flowers, new FakeSettingsRepository(), new FakeClock(), dialogs);

        Assert.True(viewModel.ShowFlowersCommand.CanExecute(null));
        Assert.True(viewModel.ShowSuppliersCommand.CanExecute(null));
        Assert.True(viewModel.ShowPackagingCommand.CanExecute(null));
        Assert.True(viewModel.ShowClientsCommand.CanExecute(null));
        Assert.True(viewModel.ShowBatchesCommand.CanExecute(null));
        Assert.True(viewModel.ShowBouquetsCommand.CanExecute(null));
        Assert.True(viewModel.ShowBuilderCommand.CanExecute(null));
        Assert.True(viewModel.ShowOrdersCommand.CanExecute(null));
        Assert.True(viewModel.ShowReportsCommand.CanExecute(null));
        Assert.True(viewModel.ShowSettingsCommand.CanExecute(null));

        viewModel.ShowFlowersCommand.Execute(null);
        viewModel.ShowSuppliersCommand.Execute(null);
        viewModel.ShowPackagingCommand.Execute(null);
        viewModel.ShowClientsCommand.Execute(null);
        viewModel.ShowBatchesCommand.Execute(null);
        viewModel.ShowBouquetsCommand.Execute(null);
        viewModel.ShowBuilderCommand.Execute(null);
        viewModel.ShowOrdersCommand.Execute(null);
        viewModel.ShowReportsCommand.Execute(null);
        viewModel.ShowSettingsCommand.Execute(null);

        Assert.Equal(1, dialogs.FlowersShown);
        Assert.Equal(1, dialogs.SuppliersShown);
        Assert.Equal(1, dialogs.PackagingShown);
        Assert.Equal(1, dialogs.ClientsShown);
        Assert.Equal(1, dialogs.BatchesShown);
        Assert.Equal(1, dialogs.BouquetsShown);
        Assert.Equal(1, dialogs.BuilderShown);
        Assert.Equal(1, dialogs.OrdersShown);
        Assert.Equal(1, dialogs.ReportsShown);
        Assert.Equal(1, dialogs.SettingsShown);
    }
}
