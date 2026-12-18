using Flora.App.Presentation;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт ReportsViewModel шага 9: отчёты по срокам и остаткам,
/// итоговые строки, продажи за период, валидации периода, Reload
/// по настройкам/IClock и независимость суммы продаж от текущих цен.
/// </summary>
public class ReportsViewModelContractTests
{
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private ReportsViewModel Create() =>
        new(_batches, _flowers, _orders, _settings, _clock);

    private void SeedReports()
    {
        _flowers.Flowers.Add(new Flower
        {
            Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7,
        });
        _flowers.Flowers.Add(new Flower
        {
            Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5,
        });

        _batches.Batches.Add(new FlowerBatch
        {
            Id = 1, FlowerId = 1, SupplierId = 1, Quantity = 5, Remaining = 5,
            ArrivedOn = new DateOnly(2026, 12, 13),
            ExpiresOn = new DateOnly(2026, 12, 19),
            PurchasePriceKopecks = 70_00,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 2, FlowerId = 1, SupplierId = 1, Quantity = 10, Remaining = 10,
            ArrivedOn = new DateOnly(2026, 12, 19),
            ExpiresOn = new DateOnly(2026, 12, 25),
            PurchasePriceKopecks = 70_00,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 3, FlowerId = 2, SupplierId = 1, Quantity = 4, Remaining = 4,
            ArrivedOn = new DateOnly(2026, 12, 14),
            ExpiresOn = new DateOnly(2026, 12, 20),
            PurchasePriceKopecks = 40_00,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 4, FlowerId = 1, SupplierId = 1, Quantity = 3, Remaining = 3,
            ArrivedOn = new DateOnly(2026, 12, 11),
            ExpiresOn = new DateOnly(2026, 12, 17),
            PurchasePriceKopecks = 70_00,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 5, FlowerId = 2, SupplierId = 1, Quantity = 2, Remaining = 0,
            ArrivedOn = new DateOnly(2026, 12, 19),
            ExpiresOn = new DateOnly(2026, 12, 25),
            PurchasePriceKopecks = 40_00,
        });
        _batches.Batches.Add(new FlowerBatch
        {
            Id = 6, FlowerId = 99, SupplierId = 1, Quantity = 2, Remaining = 2,
            ArrivedOn = new DateOnly(2026, 12, 19),
            ExpiresOn = new DateOnly(2026, 12, 25),
            PurchasePriceKopecks = 40_00,
        });
    }

    private Order AddOrder(
        long id, DateOnly createdOn, OrderStatus status, long totalKopecks,
        string? clientName = "Иванова Анна", string? bouquetName = "Нежность")
    {
        var order = new Order
        {
            Id = id,
            ClientId = clientName is null ? 0 : 1,
            BouquetId = bouquetName is null ? 0 : 1,
            CreatedOn = createdOn,
            ReadyOn = createdOn,
            Status = status,
            TotalKopecks = totalKopecks,
            Client = clientName is null ? null : new Client { Id = 1, Name = clientName },
            Bouquet = bouquetName is null ? null : new Bouquet { Id = 1, Name = bouquetName },
        };
        _orders.Orders.Add(order);
        return order;
    }

    [Fact]
    public void Constructor_LoadsShelfAndStockReports_WithTotalsAndDefaultSalesPeriod()
    {
        SeedReports();
        AddOrder(1, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 2_500_00);

        ReportsViewModel viewModel = Create();

        Assert.Equal("01.12.2026", viewModel.SalesFromText);
        Assert.Equal("18.12.2026", viewModel.SalesToText);

        Assert.Equal(4, viewModel.ShelfRows.Count);
        ReportsViewModel.ShelfReportRowViewModel expired = viewModel.ShelfRows[0];
        Assert.Equal("Роза", expired.FlowerName);
        Assert.Equal("11.12.2026", expired.ArrivedText);
        Assert.Equal("17.12.2026", expired.ExpiresText);
        Assert.Equal(0, expired.DaysLeft);
        Assert.Equal("завял", expired.StatusText);
        Assert.Equal(3, expired.Remaining);
        Assert.Equal("—", expired.PriceText);
        Assert.Equal(MoneyText.Format(0), expired.LineTotalText);

        ReportsViewModel.ShelfReportRowViewModel discounted = viewModel.ShelfRows[1];
        Assert.Equal("Роза", discounted.FlowerName);
        Assert.Equal("13.12.2026", discounted.ArrivedText);
        Assert.Equal("19.12.2026", discounted.ExpiresText);
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal("уценка 20%", discounted.StatusText);
        Assert.Equal(5, discounted.Remaining);
        Assert.Equal(MoneyText.Format(120_00), discounted.PriceText);
        Assert.Equal(MoneyText.Format(600_00), discounted.LineTotalText);

        ReportsViewModel.ShelfReportRowViewModel soon = viewModel.ShelfRows[2];
        Assert.Equal("Хризантема", soon.FlowerName);
        Assert.Equal("20.12.2026", soon.ExpiresText);
        Assert.Equal(3, soon.DaysLeft);
        Assert.Equal("скоро завянет", soon.StatusText);
        Assert.Equal(MoneyText.Format(80_00), soon.PriceText);
        Assert.Equal(MoneyText.Format(320_00), soon.LineTotalText);

        ReportsViewModel.ShelfReportRowViewModel fresh = viewModel.ShelfRows[3];
        Assert.Equal("Роза", fresh.FlowerName);
        Assert.Equal("25.12.2026", fresh.ExpiresText);
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal("свежий", fresh.StatusText);
        Assert.Equal(MoneyText.Format(150_00), fresh.PriceText);
        Assert.Equal(MoneyText.Format(1_500_00), fresh.LineTotalText);

        Assert.Equal(
            $"Итого по цене со скидкой: {MoneyText.Format(2_420_00)}",
            viewModel.ShelfTotalText);

        Assert.Equal(4, viewModel.StockRows.Count);
        Assert.Equal(
            new[] { "Роза", "Роза", "Роза", "Хризантема" },
            viewModel.StockRows.Select(r => r.FlowerName).ToArray());
        Assert.Equal(
            new[] { "17.12.2026", "19.12.2026", "25.12.2026", "20.12.2026" },
            viewModel.StockRows.Select(r => r.ExpiresText).ToArray());
        ReportsViewModel.StockReportRowViewModel firstStock = viewModel.StockRows[0];
        Assert.Equal(MoneyText.Format(70_00), firstStock.PurchasePriceText);
        Assert.Equal(MoneyText.Format(150_00), firstStock.SellingPriceText);
        Assert.Equal(MoneyText.Format(210_00), firstStock.PurchaseValueText);
        Assert.Equal(MoneyText.Format(450_00), firstStock.SellingValueText);
        Assert.Equal(
            $"Закупочная стоимость: {MoneyText.Format(1_420_00)} · "
            + $"продажная: {MoneyText.Format(3_020_00)}",
            viewModel.StockTotalText);

        ReportsViewModel.SalesReportRowViewModel sale = Assert.Single(viewModel.SalesRows);
        Assert.Equal(1, sale.Id);
        Assert.Equal("Иванова Анна", sale.ClientName);
        Assert.Equal("Нежность", sale.BouquetName);
        Assert.Equal("05.12.2026", sale.CreatedText);
        Assert.Equal(MoneyText.Format(2_500_00), sale.TotalText);
        Assert.Equal(
            $"Заказов: 1 · букетов: 1 · сумма: {MoneyText.Format(2_500_00)} · "
            + $"средний чек: {MoneyText.Format(2_500_00)}",
            viewModel.SalesSummaryText);
    }

    [Fact]
    public void BuildSales_FiltersDeliveredInclusivePeriod_SortsAndSummarizes()
    {
        SeedReports();
        AddOrder(1, new DateOnly(2026, 12, 2), OrderStatus.Delivered, 100_00);
        AddOrder(2, new DateOnly(2026, 12, 5), OrderStatus.New, 999_00);
        AddOrder(3, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 200_00);
        AddOrder(4, new DateOnly(2026, 12, 1), OrderStatus.Delivered, 50_00);
        AddOrder(5, new DateOnly(2026, 12, 19), OrderStatus.Delivered, 50_00);
        AddOrder(6, new DateOnly(2026, 12, 2), OrderStatus.Delivered, 300_00);
        AddOrder(7, new DateOnly(2026, 12, 18), OrderStatus.Delivered, 150_00);

        ReportsViewModel viewModel = Create();
        viewModel.SalesFromText = "02.12.2026";
        viewModel.SalesToText = "18.12.2026";
        viewModel.BuildSalesCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(
            new long[] { 1, 6, 3, 7 },
            viewModel.SalesRows.Select(r => r.Id).ToArray());
        Assert.Equal(
            $"Заказов: 4 · букетов: 4 · сумма: {MoneyText.Format(750_00)} · "
            + $"средний чек: {MoneyText.Format(187_50)}",
            viewModel.SalesSummaryText);
    }

    [Fact]
    public void BuildSales_InvalidStartDate_ShowsExactErrorAndKeepsPreviousResult()
    {
        SeedReports();
        AddOrder(1, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 2_500_00);
        ReportsViewModel viewModel = Create();
        string previousSummary = viewModel.SalesSummaryText;

        viewModel.SalesFromText = "не дата";
        viewModel.BuildSalesCommand.Execute(null);

        Assert.Equal(
            "Начало периода — дд.мм.гггг, например 01.12.2026.",
            viewModel.ValidationSummary);
        Assert.Single(viewModel.SalesRows);
        Assert.Equal(previousSummary, viewModel.SalesSummaryText);
    }

    [Fact]
    public void BuildSales_InvalidEndDate_ShowsExactErrorAndKeepsPreviousResult()
    {
        SeedReports();
        AddOrder(1, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 2_500_00);
        ReportsViewModel viewModel = Create();
        string previousSummary = viewModel.SalesSummaryText;

        viewModel.SalesFromText = "01.12.2026";
        viewModel.SalesToText = "32.12.2026";
        viewModel.BuildSalesCommand.Execute(null);

        Assert.Equal(
            "Конец периода — дд.мм.гггг, например 18.12.2026.",
            viewModel.ValidationSummary);
        Assert.Single(viewModel.SalesRows);
        Assert.Equal(previousSummary, viewModel.SalesSummaryText);
    }

    [Fact]
    public void BuildSales_StartAfterEnd_ShowsExactErrorAndKeepsPreviousResult()
    {
        SeedReports();
        AddOrder(1, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 2_500_00);
        ReportsViewModel viewModel = Create();
        string previousSummary = viewModel.SalesSummaryText;

        viewModel.SalesFromText = "20.12.2026";
        viewModel.SalesToText = "10.12.2026";
        viewModel.BuildSalesCommand.Execute(null);

        Assert.Equal("Начало периода позже конца.", viewModel.ValidationSummary);
        Assert.Single(viewModel.SalesRows);
        Assert.Equal(previousSummary, viewModel.SalesSummaryText);
    }

    [Fact]
    public void BuildSales_TrimsWhitespaceAroundDates_AndBuildsSuccessfully()
    {
        SeedReports();
        AddOrder(1, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 2_500_00);
        ReportsViewModel viewModel = Create();

        viewModel.SalesFromText = "  01.12.2026  ";
        viewModel.SalesToText = "   18.12.2026 ";
        viewModel.BuildSalesCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(1, Assert.Single(viewModel.SalesRows).Id);
        Assert.Equal(
            $"Заказов: 1 · букетов: 1 · сумма: {MoneyText.Format(2_500_00)} · "
            + $"средний чек: {MoneyText.Format(2_500_00)}",
            viewModel.SalesSummaryText);
    }

    [Fact]
    public void Reload_SettingsChange_ChangesShelfButNotStockPrices()
    {
        SeedReports();
        ReportsViewModel viewModel = Create();
        Assert.Equal(MoneyText.Format(120_00), viewModel.ShelfRows[1].PriceText);

        _settings.Set(SettingsKeys.DiscountPercent, "50");
        viewModel.Reload();

        Assert.Equal("уценка 50%", viewModel.ShelfRows[1].StatusText);
        Assert.Equal(MoneyText.Format(75_00), viewModel.ShelfRows[1].PriceText);
        Assert.Equal(MoneyText.Format(375_00), viewModel.ShelfRows[1].LineTotalText);
        Assert.Equal(
            $"Итого по цене со скидкой: {MoneyText.Format(2_195_00)}",
            viewModel.ShelfTotalText);

        ReportsViewModel.StockReportRowViewModel stockRow =
            viewModel.StockRows.Single(r => r.ExpiresText == "19.12.2026");
        Assert.Equal(MoneyText.Format(150_00), stockRow.SellingPriceText);
        Assert.Equal(MoneyText.Format(750_00), stockRow.SellingValueText);
        Assert.Equal(
            $"Закупочная стоимость: {MoneyText.Format(1_420_00)} · "
            + $"продажная: {MoneyText.Format(3_020_00)}",
            viewModel.StockTotalText);
    }

    [Fact]
    public void Reload_ClockMoves_ChangesShelfReport_AndKeepsSalesPeriod()
    {
        SeedReports();
        AddOrder(1, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 2_500_00);
        ReportsViewModel viewModel = Create();
        viewModel.SalesFromText = "01.12.2026";
        viewModel.SalesToText = "10.12.2026";
        viewModel.BuildSalesCommand.Execute(null);

        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        Assert.Equal("01.12.2026", viewModel.SalesFromText);
        Assert.Equal("10.12.2026", viewModel.SalesToText);
        Assert.Equal(1, Assert.Single(viewModel.SalesRows).Id);

        ReportsViewModel.ShelfReportRowViewModel expired =
            viewModel.ShelfRows.Single(r => r.ExpiresText == "19.12.2026");
        Assert.Equal("завял", expired.StatusText);
        Assert.Equal("—", expired.PriceText);
        Assert.Equal(MoneyText.Format(0), expired.LineTotalText);
        Assert.Equal(
            $"Итого по цене со скидкой: {MoneyText.Format(1_756_00)}",
            viewModel.ShelfTotalText);
    }

    [Fact]
    public void Sales_UsesFixedOrderTotalKopecks_NotCurrentPrices()
    {
        SeedReports();
        AddOrder(1, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 2_500_00);
        ReportsViewModel viewModel = Create();
        Assert.Equal(
            MoneyText.Format(2_500_00),
            Assert.Single(viewModel.SalesRows).TotalText);

        _flowers.Flowers[0].PriceKopecks = 999_00;
        _batches.Batches.Clear();
        viewModel.Reload();

        Assert.Equal(
            MoneyText.Format(2_500_00),
            Assert.Single(viewModel.SalesRows).TotalText);
        Assert.Equal(
            $"Заказов: 1 · букетов: 1 · сумма: {MoneyText.Format(2_500_00)} · "
            + $"средний чек: {MoneyText.Format(2_500_00)}",
            viewModel.SalesSummaryText);
    }

    [Fact]
    public void SalesRows_UnknownClientAndBouquet_ShowDashes()
    {
        SeedReports();
        AddOrder(
            1, new DateOnly(2026, 12, 5), OrderStatus.Delivered, 100_00,
            clientName: null, bouquetName: null);

        ReportsViewModel viewModel = Create();

        ReportsViewModel.SalesReportRowViewModel row =
            Assert.Single(viewModel.SalesRows);
        Assert.Equal("—", row.ClientName);
        Assert.Equal("—", row.BouquetName);
        Assert.Equal(MoneyText.Format(100_00), row.TotalText);
    }

    [Fact]
    public void Constructor_DefaultSalesPeriod_IsFirstOfMonthToToday()
    {
        _clock.Now = new DateTime(2026, 3, 5, 9, 0, 0);

        ReportsViewModel viewModel = Create();

        Assert.Equal("01.03.2026", viewModel.SalesFromText);
        Assert.Equal("05.03.2026", viewModel.SalesToText);
        Assert.Empty(viewModel.SalesRows);
        Assert.Equal(
            $"Заказов: 0 · букетов: 0 · сумма: {MoneyText.Format(0)} · "
            + $"средний чек: {MoneyText.Format(0)}",
            viewModel.SalesSummaryText);
    }
}
