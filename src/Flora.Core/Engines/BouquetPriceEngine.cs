using Flora.Core.Domain;

namespace Flora.Core.Engines;

/// <summary>Строка состава для расчёта цены букета: цветок и количество штук.</summary>
public sealed record BouquetLine(long FlowerId, int Quantity);

/// <summary>
/// Предложение со склада для расчёта цены букета «в сборке»: партия
/// с остатком, сроком годности и ценой штуки уже с учётом уценки.
/// </summary>
public sealed record StockOffer(
    long BatchId, long FlowerId, int Remaining, DateOnly ExpiresOn, long UnitPriceKopecks);

/// <summary>
/// Цены букетов. Норматив — docs/specs/finance-rules.md, раздел 6.
/// Готовый букет: цена вручную или по составу — сумма (цена продажи
/// цветка × количество) + цена упаковки, цены справочника без уценки.
/// Букет «в сборке»: цена по текущим остаткам — партии с остатком
/// и не завядшие (DaysLeft > 0), начиная с истекающих (ExpiresOn, Id);
/// цена штуки — цена цветка с уценкой по сроку партии; не хватает
/// какого-либо цветка — букет не собирается (null).
/// </summary>
public static class BouquetPriceEngine
{
    /// <summary>Цена готового букета по составу: Σ цена цветка × кол-во + упаковка.</summary>
    public static long CompositionPriceKopecks(
        IEnumerable<BouquetLine> lines,
        IReadOnlyDictionary<long, long> flowerPrices,
        long packagingPriceKopecks)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(flowerPrices);
        if (packagingPriceKopecks < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(packagingPriceKopecks), packagingPriceKopecks,
                "Цена упаковки не может быть отрицательной.");
        }

        long total = packagingPriceKopecks;
        foreach (BouquetLine line in lines)
        {
            if (line.Quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(lines), line.Quantity, "Количество в строке состава положительное.");
            }

            if (!flowerPrices.TryGetValue(line.FlowerId, out long price))
            {
                throw new InvalidOperationException($"Цветок не найден: {line.FlowerId}.");
            }

            if (price < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(flowerPrices), price, "Цена цветка не может быть отрицательной.");
            }

            total = checked(total + price * line.Quantity);
        }

        return total;
    }

    /// <summary>
    /// Цена букета «в сборке» по текущим остаткам с уценкой; null —
    /// суммарного остатка какого-либо цветка из состава не хватает.
    /// </summary>
    public static long? CustomPriceKopecks(
        IEnumerable<BouquetLine> lines,
        IReadOnlyList<StockOffer> offers,
        long packagingPriceKopecks)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(offers);
        if (packagingPriceKopecks < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(packagingPriceKopecks), packagingPriceKopecks,
                "Цена упаковки не может быть отрицательной.");
        }

        long total = packagingPriceKopecks;
        foreach (BouquetLine line in lines)
        {
            if (line.Quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(lines), line.Quantity, "Количество в строке состава положительное.");
            }

            int left = line.Quantity;
            long lineCost = 0;
            foreach (StockOffer offer in offers
                         .Where(o => o.FlowerId == line.FlowerId && o.Remaining > 0)
                         .OrderBy(o => o.ExpiresOn)
                         .ThenBy(o => o.BatchId))
            {
                if (offer.UnitPriceKopecks < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(offers), offer.UnitPriceKopecks,
                        "Цена предложения не может быть отрицательной.");
                }

                int take = Math.Min(left, offer.Remaining);
                lineCost = checked(lineCost + (long)take * offer.UnitPriceKopecks);
                left -= take;
                if (left == 0)
                {
                    break;
                }
            }

            if (left > 0)
            {
                return null;
            }

            total = checked(total + lineCost);
        }

        return total;
    }

    /// <summary>
    /// Суммарный остаток по цветку из предложений склада: лимит количества
    /// в конструкторе (ФТ-5.2). Нулевые и отрицательные остатки не входят.
    /// </summary>
    public static IReadOnlyDictionary<long, int> AvailableByFlower(IReadOnlyList<StockOffer> offers)
    {
        ArgumentNullException.ThrowIfNull(offers);

        var result = new Dictionary<long, int>();
        foreach (StockOffer offer in offers)
        {
            if (offer.Remaining <= 0)
            {
                continue;
            }

            result[offer.FlowerId] = result.TryGetValue(offer.FlowerId, out int current)
                ? current + offer.Remaining
                : offer.Remaining;
        }

        return result;
    }

    /// <summary>
    /// Предложения со склада на дату: партии с остатком больше нуля
    /// и не завядшие (дней до завядания больше нуля); цена штуки — цена
    /// продажи цветка с уценкой по сроку партии. Партии цветка, которого
    /// нет в справочнике, пропускаются.
    /// </summary>
    public static IReadOnlyList<StockOffer> BuildOffers(
        IEnumerable<FlowerBatch> batches,
        IReadOnlyDictionary<long, Flower> flowers,
        DateOnly today,
        ShelfPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(batches);
        ArgumentNullException.ThrowIfNull(flowers);
        ArgumentNullException.ThrowIfNull(policy);

        var result = new List<StockOffer>();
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

            BatchShelfState state = DiscountEngine.Evaluate(
                flower.PriceKopecks, batch.ExpiresOn, today, policy);
            if (state.IsExpired)
            {
                continue;
            }

            result.Add(new StockOffer(
                batch.Id,
                batch.FlowerId,
                batch.Remaining,
                batch.ExpiresOn,
                state.FinalPriceKopecks));
        }

        return result;
    }
}
