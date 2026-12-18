namespace Flora.Core.Domain;

/// <summary>Статус заказа.</summary>
public enum OrderStatus
{
    /// <summary>Новый заказ.</summary>
    New,

    /// <summary>В сборке.</summary>
    InProgress,

    /// <summary>Готов к выдаче или доставке.</summary>
    Ready,

    /// <summary>Доставлен.</summary>
    Delivered,

    /// <summary>Отменён.</summary>
    Cancelled,
}

/// <summary>
/// Заказ клиента: один букет (готовый или в сборке), срок готовности,
/// статус и доставка. Стоимость доставки входит в сумму заказа.
/// </summary>
public sealed class Order
{
    public long Id { get; set; }

    public long ClientId { get; set; }

    public long BouquetId { get; set; }

    public DateOnly CreatedOn { get; set; }

    /// <summary>Планируемый срок готовности.</summary>
    public DateOnly ReadyOn { get; set; }

    public OrderStatus Status { get; set; }

    public bool DeliveryNeeded { get; set; }

    public string? Address { get; set; }

    public DateOnly? DeliveryDate { get; set; }

    /// <summary>Стоимость доставки, копейки.</summary>
    public long DeliveryCostKopecks { get; set; }

    /// <summary>
    /// Сумма заказа на момент оформления (и правки заказа): цена букета
    /// + доставка, если она нужна, копейки. Фиксируется в заказе, чтобы
    /// отчёт продаж не зависел от последующих изменений цен и остатков.
    /// </summary>
    public long TotalKopecks { get; set; }

    public string? Note { get; set; }

    public Client? Client { get; set; }

    public Bouquet? Bouquet { get; set; }
}
