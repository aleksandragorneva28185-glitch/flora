namespace Flora.Core.Domain;

/// <summary>
/// Ручное списание с партии (бой, потеря, иная причина): количество,
/// причина и дата. Партия, с которой списали, хранит остаток;
/// история списаний — отдельные строки.
/// </summary>
public sealed class BatchWriteOff
{
    public long Id { get; set; }

    public long BatchId { get; set; }

    public int Quantity { get; set; }

    public string Reason { get; set; } = string.Empty;

    public DateOnly Date { get; set; }

    public FlowerBatch? Batch { get; set; }
}
