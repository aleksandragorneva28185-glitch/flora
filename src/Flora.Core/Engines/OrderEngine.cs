using Flora.Core.Domain;

namespace Flora.Core.Engines;

/// <summary>
/// Заказы: цепочка статусов, просрочка срока готовности и сумма заказа.
/// Норматив — docs/specs/finance-rules.md, раздел 7 (ФТ-6):
/// новый → в сборке → готов → доставлен; отмена возможна из любого
/// не завершённого статуса; «доставлен» и «отменён» — терминальные.
/// </summary>
public static class OrderEngine
{
    /// <summary>Допустим ли переход статуса.</summary>
    public static bool CanTransition(OrderStatus from, OrderStatus to) =>
        (from, to) switch
        {
            (OrderStatus.New, OrderStatus.InProgress) => true,
            (OrderStatus.New, OrderStatus.Cancelled) => true,
            (OrderStatus.InProgress, OrderStatus.Ready) => true,
            (OrderStatus.InProgress, OrderStatus.Cancelled) => true,
            (OrderStatus.Ready, OrderStatus.Delivered) => true,
            (OrderStatus.Ready, OrderStatus.Cancelled) => true,
            _ => false,
        };

    /// <summary>
    /// Заказ просрочен: срок готовности раньше сегодняшнего, а заказ ещё
    /// в работе (новый или в сборке). Готовый, доставленный и отменённый
    /// не считаются просроченными.
    /// </summary>
    public static bool IsOverdue(OrderStatus status, DateOnly readyOn, DateOnly today) =>
        status is OrderStatus.New or OrderStatus.InProgress && readyOn < today;

    /// <summary>
    /// Сумма заказа: цена букета + стоимость доставки, если доставка нужна
    /// (ФТ-6.2). Цена букета неизвестна (null) — сумма не определяется (null).
    /// </summary>
    public static long? TotalKopecks(
        long? bouquetPriceKopecks, bool deliveryNeeded, long deliveryCostKopecks)
    {
        if (bouquetPriceKopecks is long price && price < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bouquetPriceKopecks), bouquetPriceKopecks,
                "Цена букета не может быть отрицательной.");
        }

        if (deliveryCostKopecks < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(deliveryCostKopecks), deliveryCostKopecks,
                "Стоимость доставки не может быть отрицательной.");
        }

        if (bouquetPriceKopecks is null)
        {
            return null;
        }

        return checked(bouquetPriceKopecks.Value + (deliveryNeeded ? deliveryCostKopecks : 0));
    }
}
