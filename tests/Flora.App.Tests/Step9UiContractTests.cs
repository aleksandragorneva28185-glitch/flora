using System.Reflection;
using Flora.App.Presentation;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Time;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт шага 9 для UI-границы: команды отчётов/настроек главного
/// окна, реализация IDialogService в WpfDialogService, зависимости
/// конструктора и расположение код-бихайнда окон отчётов/настроек.
/// </summary>
public class Step9UiContractTests
{
    [Fact]
    public void MainViewModel_ShowReportsCommand_CallsDialogAndReloads()
    {
        var bouquets = new FakeBouquetRepository();
        var batches = new FakeFlowerBatchRepository();
        var flowers = new FakeFlowerRepository();
        var settings = new FakeSettingsRepository();
        var clock = new FakeClock { Now = new DateTime(2026, 12, 18, 10, 0, 0) };
        var dialogs = new FakeDialogService();
        var viewModel = new MainViewModel(
            bouquets, batches, flowers, settings, clock, dialogs);
        Assert.True(viewModel.ShowReportsCommand.CanExecute(null));
        Assert.Empty(viewModel.Bouquets);

        bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        viewModel.ShowReportsCommand.Execute(null);

        Assert.Equal(1, dialogs.ReportsShown);
        Assert.Equal("Нежность", Assert.Single(viewModel.Bouquets).Name);
        Assert.Equal("Букетов: 1, партий с остатком: 0", viewModel.StatusText);
    }

    [Fact]
    public void MainViewModel_ShowSettingsCommand_CallsDialogAndReloads()
    {
        var bouquets = new FakeBouquetRepository();
        var batches = new FakeFlowerBatchRepository();
        var flowers = new FakeFlowerRepository();
        var settings = new FakeSettingsRepository();
        var clock = new FakeClock { Now = new DateTime(2026, 12, 18, 10, 0, 0) };
        var dialogs = new FakeDialogService();
        var viewModel = new MainViewModel(
            bouquets, batches, flowers, settings, clock, dialogs);
        Assert.True(viewModel.ShowSettingsCommand.CanExecute(null));
        Assert.Empty(viewModel.Bouquets);

        bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        viewModel.ShowSettingsCommand.Execute(null);

        Assert.Equal(1, dialogs.SettingsShown);
        Assert.Equal("Нежность", Assert.Single(viewModel.Bouquets).Name);
        Assert.Equal("Букетов: 1, партий с остатком: 0", viewModel.StatusText);
    }

    [Fact]
    public void WpfDialogService_ImplementsIDialogService()
    {
        Type type = typeof(global::Flora.App.WpfDialogService);

        Assert.True(typeof(IDialogService).IsAssignableFrom(type));
    }

    [Fact]
    public void WpfDialogService_Constructor_HasTenContractDependenciesInOrder()
    {
        Type type = typeof(global::Flora.App.WpfDialogService);
        ConstructorInfo[] constructors = type.GetConstructors();
        Assert.Single(constructors);

        Type[] expected =
        {
            typeof(IFlowerRepository),
            typeof(ISupplierRepository),
            typeof(IPackagingRepository),
            typeof(IClientRepository),
            typeof(IFlowerBatchRepository),
            typeof(IBouquetRepository),
            typeof(IOrderRepository),
            typeof(IDataResetRepository),
            typeof(ISettingsRepository),
            typeof(IClock),
        };

        Assert.Equal(
            expected,
            constructors[0].GetParameters().Select(p => p.ParameterType).ToArray());
    }

    [Fact]
    public void ReportsAndSettingsWindowCodeBehind_TypesLiveInAppRoot_WithViewModelConstructors()
    {
        Type reports = typeof(global::Flora.App.ReportsWindow);
        Type settings = typeof(global::Flora.App.SettingsWindow);

        Assert.Equal("Flora.App", reports.Namespace);
        Assert.Equal("Flora.App", settings.Namespace);
        Assert.NotNull(reports.GetConstructor(new[] { typeof(ReportsViewModel) }));
        Assert.NotNull(settings.GetConstructor(new[] { typeof(SettingsViewModel) }));
    }
}
