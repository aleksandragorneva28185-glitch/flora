namespace Flora.Core.Domain;

/// <summary>
/// Цветок как товарная позиция: цена продажи за штуку и срок хранения
/// в днях (сколько цветок стоит после поступления). Цена не зависит
/// от партии; закупочная цена хранится у партии.
/// </summary>
public sealed class Flower
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Цена продажи за штуку, копейки.</summary>
    public long PriceKopecks { get; set; }

    /// <summary>Срок хранения после поступления, дней.</summary>
    public int ShelfLifeDays { get; set; }

    public string? Note { get; set; }
}
