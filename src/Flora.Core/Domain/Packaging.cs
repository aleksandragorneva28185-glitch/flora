namespace Flora.Core.Domain;

/// <summary>Упаковка букета: плёнка, крафт, коробка, лента.</summary>
public sealed class Packaging
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Цена упаковки, копейки.</summary>
    public long PriceKopecks { get; set; }

    /// <summary>Поставщик упаковки (необязательно).</summary>
    public long? SupplierId { get; set; }

    public string? Note { get; set; }

    public Supplier? Supplier { get; set; }
}
