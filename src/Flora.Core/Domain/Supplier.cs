namespace Flora.Core.Domain;

/// <summary>Поставщик цветов и упаковки.</summary>
public sealed class Supplier
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Note { get; set; }
}
