namespace Flora.Core.Domain;

/// <summary>Строка состава букета: цветок и количество штук.</summary>
public sealed class BouquetItem
{
    public long Id { get; set; }

    public long BouquetId { get; set; }

    public long FlowerId { get; set; }

    /// <summary>Количество штук в букете.</summary>
    public int Quantity { get; set; }

    public Bouquet? Bouquet { get; set; }

    public Flower? Flower { get; set; }
}
