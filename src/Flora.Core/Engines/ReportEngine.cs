using Flora.Core.Domain;

namespace Flora.Core.Engines;

/// <summary>Строка отчёта по срокам (ФТ-4.4): партия с остатком на дату.</summary>
public sealed record ShelfReportRow(
    long BatchId,
    long FlowerId,
    string FlowerName,
    DateOnly ArrivedOn,
    DateOnly ExpiresOn,
    int DaysLeft,
    ShelfStatus Status,
    int DiscountPercent,
    int Remaining,
    long PriceKopecks,
    long FinalPriceKopecks,
    long LineTotalKopecks);

/// <summary>Строка отчёта по остаткам (ФТ-7.2): партия с остатком по учётным ценам.</summary>
public sealed record StockReportRow(
    long BatchId,
    long FlowerId,
    string FlowerName,
    DateOnly ExpiresOn,
    int Remaining,
    long PurchasePriceKopecks,
    long SellingPriceKopecks,
    long PurchaseValueKopecks,
    long SellingValueKopecks);

/// <summary>Сводка продаж за период (ФТ-7.3): доставленные заказы.</summary>
public sealed record SalesReport(
    int OrderCount,
    int BouquetCount,
    long TotalKopecks,
    long AverageCheckKopecks,
    IReadOnlyList<Order> Orders);

/// <summary>
/// Отчёты (ФТ-7). Норматив — docs/specs/finance-rules.md, раздел 8:
/// по срокам — партии с остатком, статус и уценка, стоимость остатка
/// по цене со скидкой (завядшие — 0); по остаткам — закупочная
/// и продажная цена без уценки; продажи за период — заказы
/// в статусе «доставлен» по дате создания, сумма заказа (фиксированная)
/// и средний чек.
/// </summary>
public static class ReportEngine
{
    /// <summary>Отчёт по срокам на дату: партии с остатком, сначала срочные.</summary>
    public static IReadOnlyList<ShelfReportRow> ShelfReport(
        IEnumerable<FlowerBatch> batches,
        IReadOnlyDictionary<long, Flower> flowers,
        DateOnly today,
        ShelfPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(batches);
        ArgumentNullException.ThrowIfNull(flowers);
        ArgumentNullException.ThrowIfNull(policy);

        var rows = new List<ShelfReportRow>();
        foreach (FlowerBatch batch in batches.OrderBy(b => b.ExpiresOn).ThenBy(b => b.Id))
        {
            if (batch.Remaining <= 0)
            {
                continue;
            }

            if (!flowers.TryGetValue(batch.FlowerId, out Flower? flower))
            {
                continue;
            }

            BatchShelfState state = DiscountEngine.Evaluate(
                flower.PriceKopecks, batch.ExpiresOn, today, policy);
            long finalPrice = state.IsExpired ? 0 : state.FinalPriceKopecks;
            rows.Add(new ShelfReportRow(
                batch.Id,
                batch.FlowerId,
                flower.Name,
                batch.ArrivedOn,
                batch.ExpiresOn,
                state.DaysLeft,
                state.Status,
                state.DiscountPercent,
                batch.Remaining,
                state.PriceKopecks,
                finalPrice,
                checked(finalPrice * batch.Remaining)));
        }

        return rows;
    }

    /// <summary>
    /// Отчёт по остаткам: партии с остатком, стоимость по закупочной
    /// и продажной цене (цены справочников, без уценки).
    /// </summary>
    public static IReadOnlyList<StockReportRow> StockReport(
        IEnumerable<FlowerBatch> batches,
        IReadOnlyDictionary<long, Flower> flowers)
    {
        ArgumentNullException.ThrowIfNull(batches);
        ArgumentNullException.ThrowIfNull(flowers);

        var rows = new List<StockReportRow>();
        foreach (FlowerBatch batch in batches)
        {
            if (batch.Remaining <= 0)
            {
                continue;
            }

            if (!flowers.TryGetValue(batch.FlowerId, out Flower? flower))
            {
                continue;
            }

            long purchase = batch.PurchasePriceKopecks;
            long selling = flower.PriceKopecks;
            rows.Add(new StockReportRow(
                batch.Id,
                batch.FlowerId,
                flower.Name,
                batch.ExpiresOn,
                batch.Remaining,
                purchase,
                selling,
                checked(purchase * batch.Remaining),
                checked(selling * batch.Remaining)));
        }

        return rows
            .OrderBy(r => r.FlowerName, StringComparer.Ordinal)
            .ThenBy(r => r.ExpiresOn)
            .ThenBy(r => r.BatchId)
            .ToList();
    }

    /// <summary>
    /// Продажи за период: заказы «доставлен» с датой создания в [from, to];
    /// сумма — зафиксированные в заказах суммы, средний чек — половина
    /// копейки от нуля вверх.
    /// </summary>
    public static SalesReport SalesReport(IEnumerable<Order> orders, DateOnly from, DateOnly to)
    {
        ArgumentNullException.ThrowIfNull(orders);
        if (from > to)
        {
            throw new ArgumentException("Начало периода позже конца.", nameof(from));
        }

        List<Order> delivered = orders
            .Where(o => o.Status == OrderStatus.Delivered
                        && o.CreatedOn >= from
                        && o.CreatedOn <= to)
            .OrderBy(o => o.CreatedOn)
            .ThenBy(o => o.Id)
            .ToList();
        int count = delivered.Count;
        long total = delivered.Sum(o => o.TotalKopecks);
        long average = count == 0
            ? 0
            : (long)Math.Round((decimal)total / count, MidpointRounding.AwayFromZero);
        return new SalesReport(count, count, total, average, delivered);
    }
}
