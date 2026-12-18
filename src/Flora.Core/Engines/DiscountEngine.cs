namespace Flora.Core.Engines;

/// <summary>Статус партии по сроку годности — один, приоритетный для показа.</summary>
public enum ShelfStatus
{
    /// <summary>Свежий: дней до завядания больше порога предупреждения.</summary>
    Fresh,

    /// <summary>Скоро завянет: остаток срока не больше порога предупреждения, но уценка ещё не действует.</summary>
    ExpiringSoon,

    /// <summary>Уценён: остаток срока не больше порога уценки, применяется скидка.</summary>
    Discounted,

    /// <summary>Завял: остаток срока ноль или меньше (день после «годен до»).</summary>
    Expired,
}

/// <summary>
/// Расчёт партии на дату: дней до завядания, статус, скидка и цена продажи
/// с её учётом. Цена берётся из справочника цветов (за штуку), не закупочная.
/// </summary>
public sealed record BatchShelfState(
    int DaysLeft,
    ShelfStatus Status,
    int DiscountPercent,
    long PriceKopecks,
    long FinalPriceKopecks)
{
    public bool IsExpired => Status == ShelfStatus.Expired;

    public bool IsDiscounted => Status == ShelfStatus.Discounted;

    /// <summary>Скоро завянет — предупреждение (в том числе когда уже уценён).</summary>
    public bool IsExpiringSoon =>
        Status is ShelfStatus.ExpiringSoon or ShelfStatus.Discounted;
}

/// <summary>
/// Уценка партий по сроку годности. Норматив — docs/specs/finance-rules.md:
/// завял (DaysLeft ≤ 0) — без скидки; остаток срока ≤ discount_days и скидка
/// больше нуля — уценка; остаток срока ≤ warning_days — «скоро завянет»;
/// иначе свежий. Приоритет статуса: завял → уценка → скоро завянет → свежий.
/// </summary>
public static class DiscountEngine
{
    /// <summary>Расчёт состояния партии на дату.</summary>
    public static BatchShelfState Evaluate(
        long priceKopecks, DateOnly expiresOn, DateOnly today, ShelfPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (priceKopecks < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(priceKopecks), priceKopecks, "Цена не может быть отрицательной.");
        }

        int daysLeft = ShelfLifeEngine.DaysLeft(expiresOn, today);

        if (daysLeft <= 0)
        {
            return new BatchShelfState(
                daysLeft, ShelfStatus.Expired, 0, priceKopecks, priceKopecks);
        }

        if (policy.DiscountPercent > 0 && daysLeft <= policy.DiscountDays)
        {
            long finalPrice = PriceWithDiscount(priceKopecks, policy.DiscountPercent);
            return new BatchShelfState(
                daysLeft, ShelfStatus.Discounted, policy.DiscountPercent, priceKopecks, finalPrice);
        }

        if (daysLeft <= policy.WarningDays)
        {
            return new BatchShelfState(
                daysLeft, ShelfStatus.ExpiringSoon, 0, priceKopecks, priceKopecks);
        }

        return new BatchShelfState(
            daysLeft, ShelfStatus.Fresh, 0, priceKopecks, priceKopecks);
    }

    /// <summary>
    /// Цена со скидкой: round(цена × (100 − скидка) / 100), половина копейки
    /// округляется от нуля вверх. Скидка 0 — цена не меняется.
    /// </summary>
    public static long PriceWithDiscount(long priceKopecks, int discountPercent)
    {
        if (priceKopecks < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(priceKopecks), priceKopecks, "Цена не может быть отрицательной.");
        }

        if (discountPercent < 0 || discountPercent > ShelfPolicy.MaxDiscountPercent)
        {
            throw new ArgumentOutOfRangeException(
                nameof(discountPercent), discountPercent,
                $"Скидка — от 0 до {ShelfPolicy.MaxDiscountPercent} %.");
        }

        if (discountPercent == 0)
        {
            return priceKopecks;
        }

        decimal raw = priceKopecks * (100m - discountPercent) / 100m;
        return (long)Math.Round(raw, MidpointRounding.AwayFromZero);
    }
}
