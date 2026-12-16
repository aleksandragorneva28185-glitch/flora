namespace Flora.Core.Domain;

/// <summary>Тип букета: готовый (каталожный) или в сборке.</summary>
public enum BouquetKind
{
    /// <summary>Готовый букет из каталога: цена задана.</summary>
    Ready,

    /// <summary>Букет в сборке: состав и цена определяются под заказ.</summary>
    Custom,
}

/// <summary>
/// Букет: название, тип, состав из цветов (строка на цветок и количество),
/// упаковка и цена. У готового цена задаётся, у сборки — рассчитывается
/// по текущим остаткам (движок цены — на шаге 6–7).
/// </summary>
public sealed class Bouquet
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public BouquetKind Kind { get; set; }

    public long? PackagingId { get; set; }

    /// <summary>Цена готового букета, копейки; у сборки может быть null.</summary>
    public long? PriceKopecks { get; set; }

    public string? Note { get; set; }

    public Packaging? Packaging { get; set; }

    public List<BouquetItem> Items { get; set; } = new();
}
