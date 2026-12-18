using Flora.App.Presentation;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Окно отчётов (ФТ-7): отчёт по срокам (статус, уценка, стоимость остатка
/// по цене со скидкой; завядшие — 0), по остаткам (закупочная и продажная
/// цена без уценки), продажи за период (доставленные заказы по дате
/// создания: сумма, количество букетов, средний чек; проверка периода).
/// </summary>
public class ReportsViewModelTests
{
    private readonly FakeFlowerBatchRepository _batches = new();
    private readonly FakeFlowerRepository _flowers = new();
    private readonly FakeOrderRepository _orders = new();
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeClock _clock = new() { Now = new DateTime(2026, 12, 18, 10, 0, 0) };

    private ReportsViewModel Create() =>
        new(_batches, _flowers, _orders, _settings, _clock);

    private void Seed()
    {
        _flowers.Flowers.Add(new Flower { Id = 1, Name = "Роза", PriceKopecks = 150_00, ShelfLifeDays = 7 });
        _flowers.Flowers.Add(new Flower { Id = 2, Name = "Хризантема", PriceKopecks = 80_00, ShelfLifeDays = 5 });

        // 18.12.2026: id 1 — роза 19.12 (5 шт) → уценка 20 % → 120,00, итог 600,00;
        // id 2 — роза 17.12 (3 шт) → завяла, цена «—», итог 0;
        // id 3 — хризантема 25.12 (4 шт) → свежая 80,00, итог 320,00;
        // id 4 — хризантема 25.12, остаток 0 → в отчётах не показывается.
        _batches.Batches.Add(Batch(1, 1, 5, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 19), 90_00));
        _batches.Batches.Add(Batch(2, 1, 3, new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 17), 90_00));
        _batches.Batches.Add(Batch(3, 2, 4, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 25), 40_00));
        _batches.Batches.Add(Batch(4, 2, 0, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 25), 40_00));
    }

    private static FlowerBatch Batch(
        long id, long flowerId, int remaining, DateOnly arrivedOn, DateOnly expiresOn, long purchase) =>
        new()
        {
            Id = id,
            FlowerId = flowerId,
            SupplierId = 1,
            Quantity = Math.Max(remaining, 1),
            Remaining = remaining,
            ArrivedOn = arrivedOn,
            ExpiresOn = expiresOn,
            PurchasePriceKopecks = purchase,
        };

    private static Order Order(
        long id,
        DateOnly createdOn,
        long totalKopecks,
        OrderStatus status,
        string clientName,
        string bouquetName) =>
        new()
        {
            Id = id,
            ClientId = id,
            BouquetId = id,
            CreatedOn = createdOn,
            ReadyOn = createdOn,
            Status = status,
            TotalKopecks = totalKopecks,
            Client = new Client { Id = id, Name = clientName },
            Bouquet = new Bouquet { Id = id, Name = bouquetName },
        };

    private void SeedOrders()
    {
        _orders.Orders.Add(Order(1, new DateOnly(2026, 12, 10), 1_000_00, OrderStatus.Delivered, "Иванова Анна", "Нежность"));
        _orders.Orders.Add(Order(2, new DateOnly(2026, 12, 18), 500_00, OrderStatus.Delivered, "Петров Иван", "Сборка"));
        _orders.Orders.Add(Order(3, new DateOnly(2026, 12, 15), 300_00, OrderStatus.New, "Иванова Анна", "Нежность"));
        _orders.Orders.Add(Order(4, new DateOnly(2026, 11, 19), 400_00, OrderStatus.Delivered, "Петров Иван", "Сборка"));
    }

    [Fact]
    public void Constructor_LoadsShelfReport_RowsStatusesDiscountsAndTotals()
    {
        Seed();

        ReportsViewModel viewModel = Create();

        Assert.Equal(new long[] { 2, 1, 3 }, viewModel.ShelfRows.Select(r => r.Row.BatchId).ToArray());

        ReportsViewModel.ShelfReportRowViewModel expired = viewModel.ShelfRows[0];
        Assert.Equal("Роза", expired.FlowerName);
        Assert.Equal("13.12.2026", expired.ArrivedText);
        Assert.Equal("17.12.2026", expired.ExpiresText);
        Assert.Equal(0, expired.DaysLeft);
        Assert.Equal("завял", expired.StatusText);
        Assert.Equal(3, expired.Remaining);
        Assert.Equal("—", expired.PriceText);
        Assert.Equal(MoneyText.Format(0), expired.LineTotalText);

        ReportsViewModel.ShelfReportRowViewModel discounted = viewModel.ShelfRows[1];
        Assert.Equal("Роза", discounted.FlowerName);
        Assert.Equal("15.12.2026", discounted.ArrivedText);
        Assert.Equal("19.12.2026", discounted.ExpiresText);
        Assert.Equal(2, discounted.DaysLeft);
        Assert.Equal("уценка 20%", discounted.StatusText);
        Assert.Equal(5, discounted.Remaining);
        Assert.Equal(MoneyText.Format(120_00), discounted.PriceText);
        Assert.Equal(MoneyText.Format(600_00), discounted.LineTotalText);

        ReportsViewModel.ShelfReportRowViewModel fresh = viewModel.ShelfRows[2];
        Assert.Equal("Хризантема", fresh.FlowerName);
        Assert.Equal(8, fresh.DaysLeft);
        Assert.Equal("свежий", fresh.StatusText);
        Assert.Equal(MoneyText.Format(80_00), fresh.PriceText);
        Assert.Equal(MoneyText.Format(320_00), fresh.LineTotalText);

        // 600 + 0 + 320 = 920,00.
        Assert.Equal($"Итого по цене со скидкой: {MoneyText.Format(920_00)}", viewModel.ShelfTotalText);
    }

    [Fact]
    public void Constructor_LoadsStockReport_PurchaseAndSellingValuesWithoutDiscount()
    {
        Seed();

        ReportsViewModel viewModel = Create();

        // Сортировка: имя, срок, id: роза 17.12 (id 2), роза 19.12 (id 1), хризантема 25.12 (id 3).
        Assert.Equal(new long[] { 2, 1, 3 }, viewModel.StockRows.Select(r => r.Row.BatchId).ToArray());

        ReportsViewModel.StockReportRowViewModel expired = viewModel.StockRows[0];
        Assert.Equal("Роза", expired.FlowerName);
        Assert.Equal("17.12.2026", expired.ExpiresText);
        Assert.Equal(3, expired.Remaining);
        Assert.Equal(MoneyText.Format(90_00), expired.PurchasePriceText);
        Assert.Equal(MoneyText.Format(150_00), expired.SellingPriceText);
        Assert.Equal(MoneyText.Format(270_00), expired.PurchaseValueText);
        Assert.Equal(MoneyText.Format(450_00), expired.SellingValueText);

        ReportsViewModel.StockReportRowViewModel chrys = viewModel.StockRows[2];
        Assert.Equal(MoneyText.Format(40_00), chrys.PurchasePriceText);
        Assert.Equal(MoneyText.Format(80_00), chrys.SellingPriceText);
        Assert.Equal(MoneyText.Format(160_00), chrys.PurchaseValueText);
        Assert.Equal(MoneyText.Format(320_00), chrys.SellingValueText);

        // Закупка: 270 + 450 + 160 = 880,00; продажа: 450 + 750 + 320 = 1 520,00.
        Assert.Equal(
            $"Закупочная стоимость: {MoneyText.Format(880_00)} · продажная: {MoneyText.Format(1_520_00)}",
            viewModel.StockTotalText);
    }

    [Fact]
    public void Constructor_DefaultSalesPeriodIsCurrentMonth_AndSalesSummaryIsBuilt()
    {
        Seed();
        SeedOrders();

        ReportsViewModel viewModel = Create();

        Assert.Equal("01.12.2026", viewModel.SalesFromText);
        Assert.Equal("18.12.2026", viewModel.SalesToText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);

        Assert.Equal(new long[] { 1, 2 }, viewModel.SalesRows.Select(r => r.Id).ToArray());
        ReportsViewModel.SalesReportRowViewModel first = viewModel.SalesRows[0];
        Assert.Equal("Иванова Анна", first.ClientName);
        Assert.Equal("Нежность", first.BouquetName);
        Assert.Equal("10.12.2026", first.CreatedText);
        Assert.Equal(MoneyText.Format(1_000_00), first.TotalText);

        Assert.Equal(
            $"Заказов: 2 · букетов: 2 · сумма: {MoneyText.Format(1_500_00)} · "
            + $"средний чек: {MoneyText.Format(750_00)}",
            viewModel.SalesSummaryText);
    }

    [Fact]
    public void BuildSales_WiderPeriod_IncludesEarlierDelivered_SkipsNonDelivered()
    {
        Seed();
        SeedOrders();
        ReportsViewModel viewModel = Create();

        viewModel.SalesFromText = "01.11.2026";
        viewModel.BuildSalesCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(new long[] { 4, 1, 2 }, viewModel.SalesRows.Select(r => r.Id).ToArray());
        // 400 + 1 000 + 500 = 1 900,00; 190 000 / 3 = 63 333,33 коп. → 63 333 коп.
        Assert.Equal(
            $"Заказов: 3 · букетов: 3 · сумма: {MoneyText.Format(1_900_00)} · "
            + $"средний чек: {MoneyText.Format(633_33)}",
            viewModel.SalesSummaryText);
    }

    [Fact]
    public void BuildSales_InvalidPeriod_ShowsExactErrors()
    {
        Seed();
        SeedOrders();
        ReportsViewModel viewModel = Create();

        viewModel.SalesFromText = "01.12";
        viewModel.BuildSalesCommand.Execute(null);
        Assert.Equal("Начало периода — дд.мм.гггг, например 01.12.2026.", viewModel.ValidationSummary);

        viewModel.SalesFromText = "01.12.2026";
        viewModel.SalesToText = "не дата";
        viewModel.BuildSalesCommand.Execute(null);
        Assert.Equal("Конец периода — дд.мм.гггг, например 18.12.2026.", viewModel.ValidationSummary);

        viewModel.SalesToText = "01.11.2026";
        viewModel.BuildSalesCommand.Execute(null);
        Assert.Equal("Начало периода позже конца.", viewModel.ValidationSummary);
    }

    [Fact]
    public void BuildSales_TrimsFields_AcceptsWhitespace()
    {
        Seed();
        SeedOrders();
        ReportsViewModel viewModel = Create();

        viewModel.SalesFromText = " 01.12.2026 ";
        viewModel.SalesToText = " 10.12.2026 ";
        viewModel.BuildSalesCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(new long[] { 1 }, viewModel.SalesRows.Select(r => r.Id).ToArray());
        Assert.Equal(
            $"Заказов: 1 · букетов: 1 · сумма: {MoneyText.Format(1_000_00)} · "
            + $"средний чек: {MoneyText.Format(1_000_00)}",
            viewModel.SalesSummaryText);
    }

    [Fact]
    public void Reload_RecalculatesShelfAndStock_WhenSettingsChange()
    {
        Seed();
        ReportsViewModel viewModel = Create();
        Assert.Equal(
            MoneyText.Format(600_00),
            viewModel.ShelfRows.Single(r => r.Row.BatchId == 1).LineTotalText);

        // Скидка 50 %: роза 150,00 → 75,00; итог 5 × 75,00 = 375,00.
        _settings.Values[SettingsKeys.DiscountPercent] = "50";
        viewModel.Reload();

        ReportsViewModel.ShelfReportRowViewModel row = viewModel.ShelfRows.Single(r => r.Row.BatchId == 1);
        Assert.Equal("уценка 50%", row.StatusText);
        Assert.Equal(MoneyText.Format(75_00), row.PriceText);
        Assert.Equal(MoneyText.Format(375_00), row.LineTotalText);
        // 375 + 0 + 320 = 695,00; отчёт по остаткам не зависит от скидки.
        Assert.Equal($"Итого по цене со скидкой: {MoneyText.Format(695_00)}", viewModel.ShelfTotalText);
        Assert.Equal(MoneyText.Format(150_00), viewModel.StockRows[1].SellingPriceText);
    }

    [Fact]
    public void Reload_WhenClockMoves_RebuildsShelfReportAndKeepsSalesPeriod()
    {
        Seed();
        SeedOrders();
        ReportsViewModel viewModel = Create();
        // Период изменён вручную — Reload его не сбрасывает.
        viewModel.SalesFromText = "01.11.2026";
        viewModel.BuildSalesCommand.Execute(null);

        // 20.12: роза 19.12 завяла (0), хризантема 25.12 — дней 6 → свежая.
        _clock.Now = new DateTime(2026, 12, 20, 10, 0, 0);
        viewModel.Reload();

        Assert.Equal(new long[] { 2, 1, 3 }, viewModel.ShelfRows.Select(r => r.Row.BatchId).ToArray());
        ReportsViewModel.ShelfReportRowViewModel newlyExpired = viewModel.ShelfRows[1];
        Assert.Equal("завял", newlyExpired.StatusText);
        Assert.Equal("—", newlyExpired.PriceText);
        Assert.Equal(MoneyText.Format(0), newlyExpired.LineTotalText);
        Assert.Equal($"Итого по цене со скидкой: {MoneyText.Format(320_00)}", viewModel.ShelfTotalText);
        Assert.Equal("01.11.2026", viewModel.SalesFromText);
        Assert.Equal(new long[] { 4, 1, 2 }, viewModel.SalesRows.Select(r => r.Id).ToArray());
    }

    [Fact]
    public void Reload_NoData_ShowsZeroTotalsAndEmptySummaries()
    {
        ReportsViewModel viewModel = Create();

        Assert.Empty(viewModel.ShelfRows);
        Assert.Empty(viewModel.StockRows);
        Assert.Empty(viewModel.SalesRows);
        Assert.Equal($"Итого по цене со скидкой: {MoneyText.Format(0)}", viewModel.ShelfTotalText);
        Assert.Equal(
            $"Закупочная стоимость: {MoneyText.Format(0)} · продажная: {MoneyText.Format(0)}",
            viewModel.StockTotalText);
        Assert.Equal(
            $"Заказов: 0 · букетов: 0 · сумма: {MoneyText.Format(0)} · "
            + $"средний чек: {MoneyText.Format(0)}",
            viewModel.SalesSummaryText);
    }
}
