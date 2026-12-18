using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт UI-оболочки заказов: подписи OrderStatusText и команда
/// ShowOrdersCommand главного окна с вызовом диалога и перечитыванием.
/// </summary>
public class OrdersUiContractTests
{
    [Theory]
    [InlineData(OrderStatus.New, "новый")]
    [InlineData(OrderStatus.InProgress, "в сборке")]
    [InlineData(OrderStatus.Ready, "готов")]
    [InlineData(OrderStatus.Delivered, "доставлен")]
    [InlineData(OrderStatus.Cancelled, "отменён")]
    public void OrderStatusText_For_AllStatuses_ReturnsExpectedLabel(
        OrderStatus status, string expected)
    {
        Assert.Equal(expected, OrderStatusText.For(status));
    }

    [Fact]
    public void ShowOrdersCommand_CallsDialogAndReloadsMainWindow()
    {
        var bouquets = new FakeBouquetRepository();
        var batches = new FakeFlowerBatchRepository();
        var flowers = new FakeFlowerRepository();
        var settings = new FakeSettingsRepository();
        var clock = new FakeClock { Now = new DateTime(2026, 12, 18, 10, 0, 0) };
        var dialogs = new FakeDialogService();
        var viewModel = new MainViewModel(
            bouquets, batches, flowers, settings, clock, dialogs);

        Assert.True(viewModel.ShowOrdersCommand.CanExecute(null));
        Assert.Empty(viewModel.Bouquets);

        // Диалог заказов/справочников изменил данные — главное окно перечитывает каталог.
        bouquets.Bouquets.Add(new Bouquet
        {
            Id = 1, Name = "Нежность", Kind = BouquetKind.Ready, PriceKopecks = 2_500_00,
        });
        viewModel.ShowOrdersCommand.Execute(null);

        Assert.Equal(1, dialogs.OrdersShown);
        Assert.Equal("Нежность", Assert.Single(viewModel.Bouquets).Name);
        Assert.Equal("Букетов: 1, партий с остатком: 0", viewModel.StatusText);
    }
}
