using Flora.Core.Domain;

namespace Flora.App.Presentation;

/// <summary>Подписи статусов заказа по ФТ-6.1: новый, в сборке, готов, доставлен, отменён.</summary>
public static class OrderStatusText
{
    public const string New = "новый";

    public const string InProgress = "в сборке";

    public const string Ready = "готов";

    public const string Delivered = "доставлен";

    public const string Cancelled = "отменён";

    public static string For(OrderStatus status) => status switch
    {
        OrderStatus.New => New,
        OrderStatus.InProgress => InProgress,
        OrderStatus.Ready => Ready,
        OrderStatus.Delivered => Delivered,
        OrderStatus.Cancelled => Cancelled,
        _ => "—",
    };
}
