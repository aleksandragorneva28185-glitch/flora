using Flora.Core.Domain;

namespace Flora.App.Presentation;

/// <summary>
/// Строка каталога букетов: название, тип, состав, упаковка, цена.
/// Цена приходит уже вычисленной (у готового — заданная, у сборки —
/// расчёт по остаткам); null — цены нет. Только чтение.
/// </summary>
public sealed class BouquetRowViewModel
{
    public BouquetRowViewModel(Bouquet bouquet, long? effectivePriceKopecks)
    {
        ArgumentNullException.ThrowIfNull(bouquet);

        Name = bouquet.Name;
        KindText = bouquet.Kind == BouquetKind.Ready ? "готовый" : "в сборке";
        CompositionText = bouquet.Items.Count == 0
            ? "—"
            : string.Join(", ", bouquet.Items.Select(item =>
                $"{item.Flower?.Name ?? "?"} ×{item.Quantity}"));
        PackagingText = bouquet.Packaging?.Name ?? "—";
        PriceText = effectivePriceKopecks is long price ? MoneyText.Format(price) : "—";
    }

    public string Name { get; }

    public string KindText { get; }

    public string CompositionText { get; }

    public string PackagingText { get; }

    public string PriceText { get; }
}
