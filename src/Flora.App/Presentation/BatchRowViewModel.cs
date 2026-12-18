using System.Globalization;
using Flora.Core.Domain;
using Flora.Core.Engines;

namespace Flora.App.Presentation;

/// <summary>
/// Строка панели сроков: партия с остатком — цветок, остаток, дата
/// годности, дней до завядания, статус («скоро завянет», «уценка N%»,
/// «завял») и цена продажи с учётом скидки. Цветок может быть неизвестен
/// (запись справочника удалена) — тогда имя и цена показываются «—».
/// </summary>
public sealed class BatchRowViewModel
{
    public BatchRowViewModel(
        FlowerBatch batch, string flowerName, long? priceKopecks, DateOnly today, ShelfPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(policy);

        FlowerName = flowerName;
        Remaining = batch.Remaining;
        ExpiresOn = batch.ExpiresOn;
        ExpiresText = batch.ExpiresOn.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        BatchShelfState state = DiscountEngine.Evaluate(
            priceKopecks ?? 0, batch.ExpiresOn, today, policy);
        DaysLeft = state.DaysLeft;
        Status = state.Status;
        DiscountPercent = state.DiscountPercent;
        StatusText = ShelfStatusText.For(state);
        PriceText = priceKopecks is null || state.IsExpired
            ? "—"
            : MoneyText.Format(state.FinalPriceKopecks);
    }

    public string FlowerName { get; }

    public int Remaining { get; }

    public DateOnly ExpiresOn { get; }

    public string ExpiresText { get; }

    /// <summary>Дней до завядания, включая сегодняшний: 1 — последний день, 0 и меньше — завял.</summary>
    public int DaysLeft { get; }

    public ShelfStatus Status { get; }

    public int DiscountPercent { get; }

    public string StatusText { get; }

    /// <summary>Цена продажи с учётом скидки; «—» у завядшей партии или без цветка.</summary>
    public string PriceText { get; }
}
