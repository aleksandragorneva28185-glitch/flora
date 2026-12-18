namespace Flora.Core.Domain;

/// <summary>
/// Расход состава заказа: сколько штук цветка списано с конкретной партии
/// при переводе заказа в статус «готов» (ФТ-6.3). По этим строкам отмена
/// заказа возвращает остаток на те же партии.
/// </summary>
public sealed class OrderStockUse
{
    public long Id { get; set; }

    public long OrderId { get; set; }

    public long BatchId { get; set; }

    /// <summary>Списанное количество, штук.</summary>
    public int Quantity { get; set; }

    public Order? Order { get; set; }

    public FlowerBatch? Batch { get; set; }
}
