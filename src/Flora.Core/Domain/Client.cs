namespace Flora.Core.Domain;

/// <summary>Клиент магазина.</summary>
public sealed class Client
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Note { get; set; }
}
