namespace Flora.Core.Domain;

/// <summary>
/// Партия цветов — конкретное поступление. Срок годности фиксируется
/// при поступлении (дата поступления + срок хранения цветка) и дальше
/// не меняется: изменение справочника не переписывает историю.
/// Остаток уменьшается при использовании в букете или списании.
/// </summary>
public sealed class FlowerBatch
{
    public long Id { get; set; }

    public long FlowerId { get; set; }

    public long SupplierId { get; set; }

    /// <summary>Поступившее количество, штук.</summary>
    public int Quantity { get; set; }

    /// <summary>Остаток, штук.</summary>
    public int Remaining { get; set; }

    public DateOnly ArrivedOn { get; set; }

    /// <summary>Дата, до которой цветок свежий (включительно).</summary>
    public DateOnly ExpiresOn { get; set; }

    /// <summary>Закупочная цена за штуку, копейки.</summary>
    public long PurchasePriceKopecks { get; set; }

    public string? Note { get; set; }

    public Flower? Flower { get; set; }

    public Supplier? Supplier { get; set; }
}
