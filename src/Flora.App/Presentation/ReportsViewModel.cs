using System.Collections.ObjectModel;
using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;
using Flora.Core.Time;

namespace Flora.App.Presentation;

/// <summary>
/// Окно отчётов (ФТ-7): по срокам (ФТ-4.4 — партии с остатком, статус,
/// уценка, стоимость по цене со скидкой), по остаткам (закупочная
/// и продажная цена) и продажи за период (доставленные заказы по дате
/// создания: сумма, количество букетов, средний чек). Расчёты —
/// ReportEngine; окно только показывает и разбирает период.
/// </summary>
public sealed class ReportsViewModel : ViewModelBase
{
    private readonly IFlowerBatchRepository _batches;
    private readonly IFlowerRepository _flowers;
    private readonly IOrderRepository _orders;
    private readonly ISettingsRepository _settings;
    private readonly IClock _clock;

    private string _salesFromText;
    private string _salesToText;
    private string _shelfTotalText = string.Empty;
    private string _stockTotalText = string.Empty;
    private string _salesSummaryText = string.Empty;
    private string _validationSummary = string.Empty;

    public ReportsViewModel(
        IFlowerBatchRepository batches,
        IFlowerRepository flowers,
        IOrderRepository orders,
        ISettingsRepository settings,
        IClock clock)
    {
        _batches = batches;
        _flowers = flowers;
        _orders = orders;
        _settings = settings;
        _clock = clock;

        DateOnly today = Today();
        _salesFromText = new DateOnly(today.Year, today.Month, 1).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        _salesToText = today.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        ShelfRows = new ObservableCollection<ShelfReportRowViewModel>();
        StockRows = new ObservableCollection<StockReportRowViewModel>();
        SalesRows = new ObservableCollection<SalesReportRowViewModel>();
        BuildSalesCommand = new RelayCommand(BuildSales);

        Reload();
    }

    /// <summary>Отчёт по срокам: партии с остатком, сначала срочные.</summary>
    public ObservableCollection<ShelfReportRowViewModel> ShelfRows { get; }

    /// <summary>Отчёт по остаткам: партии с остатком по учётным ценам.</summary>
    public ObservableCollection<StockReportRowViewModel> StockRows { get; }

    /// <summary>Продажи за период: доставленные заказы.</summary>
    public ObservableCollection<SalesReportRowViewModel> SalesRows { get; }

    public string SalesFromText
    {
        get => _salesFromText;
        set => SetProperty(ref _salesFromText, value);
    }

    public string SalesToText
    {
        get => _salesToText;
        set => SetProperty(ref _salesToText, value);
    }

    public string ShelfTotalText
    {
        get => _shelfTotalText;
        private set => SetProperty(ref _shelfTotalText, value);
    }

    public string StockTotalText
    {
        get => _stockTotalText;
        private set => SetProperty(ref _stockTotalText, value);
    }

    public string SalesSummaryText
    {
        get => _salesSummaryText;
        private set => SetProperty(ref _salesSummaryText, value);
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    public RelayCommand BuildSalesCommand { get; }

    public void Reload()
    {
        DateOnly today = Today();
        ShelfPolicy policy = ShelfPolicy.From(_settings);
        Dictionary<long, Flower> flowers = _flowers.ListAll().ToDictionary(f => f.Id);
        List<FlowerBatch> batches = _batches.ListAll().ToList();

        IReadOnlyList<ShelfReportRow> shelf = ReportEngine.ShelfReport(batches, flowers, today, policy);
        ShelfRows.Clear();
        foreach (ShelfReportRow row in shelf)
        {
            ShelfRows.Add(new ShelfReportRowViewModel(row));
        }

        ShelfTotalText = $"Итого по цене со скидкой: {MoneyText.Format(shelf.Sum(r => r.LineTotalKopecks))}";

        IReadOnlyList<StockReportRow> stock = ReportEngine.StockReport(batches, flowers);
        StockRows.Clear();
        foreach (StockReportRow row in stock)
        {
            StockRows.Add(new StockReportRowViewModel(row));
        }

        StockTotalText = $"Закупочная стоимость: {MoneyText.Format(stock.Sum(r => r.PurchaseValueKopecks))} · "
            + $"продажная: {MoneyText.Format(stock.Sum(r => r.SellingValueKopecks))}";

        BuildSales();
    }

    private void BuildSales()
    {
        if (!DateOnly.TryParseExact(
                SalesFromText.Trim(),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly from))
        {
            ValidationSummary = "Начало периода — дд.мм.гггг, например 01.12.2026.";
            return;
        }

        if (!DateOnly.TryParseExact(
                SalesToText.Trim(),
                "dd.MM.yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly to))
        {
            ValidationSummary = "Конец периода — дд.мм.гггг, например 18.12.2026.";
            return;
        }

        if (from > to)
        {
            ValidationSummary = "Начало периода позже конца.";
            return;
        }

        ValidationSummary = string.Empty;
        SalesReport report = ReportEngine.SalesReport(_orders.ListAll(), from, to);
        SalesRows.Clear();
        foreach (Order order in report.Orders)
        {
            SalesRows.Add(new SalesReportRowViewModel(order));
        }

        SalesSummaryText = $"Заказов: {report.OrderCount} · букетов: {report.BouquetCount} · "
            + $"сумма: {MoneyText.Format(report.TotalKopecks)} · "
            + $"средний чек: {MoneyText.Format(report.AverageCheckKopecks)}";
    }

    private DateOnly Today() => DateOnly.FromDateTime(_clock.Now);

    public sealed record ShelfReportRowViewModel(ShelfReportRow Row)
    {
        public string FlowerName => Row.FlowerName;

        public string ArrivedText => Row.ArrivedOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public string ExpiresText => Row.ExpiresOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public int DaysLeft => Row.DaysLeft;

        public string StatusText => ShelfStatusText.For(Row.Status, Row.DiscountPercent);

        public int Remaining => Row.Remaining;

        /// <summary>Цена продажи с учётом скидки; у завядшей партии — «—».</summary>
        public string PriceText => Row.Status == ShelfStatus.Expired
            ? "—"
            : MoneyText.Format(Row.FinalPriceKopecks);

        /// <summary>Стоимость остатка по цене со скидкой (завядшие — 0,00 ₽).</summary>
        public string LineTotalText => MoneyText.Format(Row.LineTotalKopecks);
    }

    public sealed record StockReportRowViewModel(StockReportRow Row)
    {
        public string FlowerName => Row.FlowerName;

        public string ExpiresText => Row.ExpiresOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public int Remaining => Row.Remaining;

        public string PurchasePriceText => MoneyText.Format(Row.PurchasePriceKopecks);

        public string SellingPriceText => MoneyText.Format(Row.SellingPriceKopecks);

        public string PurchaseValueText => MoneyText.Format(Row.PurchaseValueKopecks);

        public string SellingValueText => MoneyText.Format(Row.SellingValueKopecks);
    }

    public sealed record SalesReportRowViewModel(Order Order)
    {
        public long Id => Order.Id;

        public string ClientName => Order.Client?.Name ?? "—";

        public string BouquetName => Order.Bouquet?.Name ?? "—";

        public string CreatedText => Order.CreatedOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        public string TotalText => MoneyText.Format(Order.TotalKopecks);
    }
}
