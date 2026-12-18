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
        return state.Status switch
        {
            ShelfStatus.Fresh => Fresh,
            ShelfStatus.ExpiringSoon => ExpiringSoon,
            ShelfStatus.Discounted => $"уценка {state.DiscountPercent}%",
            ShelfStatus.Expired => Expired,
            _ => "—",
        };
    }
}
