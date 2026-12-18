namespace Flora.Core.Engines;

/// <summary>
/// Сроки годности партий. Срок хранения N дней считается включая день
/// поступления: поступил 1-го, срок 7 → свежий 1–7, «годен до» — 7-е
/// (ExpiresOn = ArrivedOn + N − 1). Дней до завядания — включая
/// сегодняшний: в последний день 1, на следующий день 0 и меньше —
/// цветок завял.
/// </summary>
public static class ShelfLifeEngine
{
    /// <summary>Дата, до которой цветок свежий (последний день срока).</summary>
    public static DateOnly ExpiresOn(DateOnly arrivedOn, int shelfLifeDays)
    {
        if (shelfLifeDays <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(shelfLifeDays), shelfLifeDays, "Срок хранения положительный.");
        }

        return arrivedOn.AddDays(shelfLifeDays - 1);
    }

    /// <summary>
    /// Дней до завядания: сегодня — последний день срока → 1;
    /// на следующий день → 0 (завял); давно завял → отрицательное.
    /// </summary>
    public static int DaysLeft(DateOnly expiresOn, DateOnly today) =>
        expiresOn.DayNumber - today.DayNumber + 1;
}
