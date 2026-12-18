using Flora.Core.Engines;

namespace Flora.App.Presentation;

/// <summary>Подписи статуса партии для таблиц: «свежий», «скоро завянет», «уценка N%», «завял».</summary>
public static class ShelfStatusText
{
    public const string Fresh = "свежий";

    public const string ExpiringSoon = "скоро завянет";

    public const string Expired = "завял";

    public static string For(BatchShelfState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return For(state.Status, state.DiscountPercent);
    }

    public static string For(ShelfStatus status, int discountPercent) => status switch
    {
        ShelfStatus.Fresh => Fresh,
        ShelfStatus.ExpiringSoon => ExpiringSoon,
        ShelfStatus.Discounted => $"уценка {discountPercent}%",
        ShelfStatus.Expired => Expired,
        _ => "—",
    };
}
