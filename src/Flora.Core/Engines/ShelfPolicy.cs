using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;

namespace Flora.Core.Engines;

/// <summary>
/// Пороги сроков и уценки: за сколько дней предупреждать о завядании
/// (warning_days), за сколько дней уценивать (discount_days) и на сколько
/// процентов (discount_percent). Хранятся в таблице settings; отсутствующее,
/// нечисловое или выходящее за диапазон значение читается как значение
/// по умолчанию (3 дня, 2 дня, 20 %). Норматив — docs/specs/finance-rules.md.
/// </summary>
public sealed record ShelfPolicy(int WarningDays, int DiscountDays, int DiscountPercent)
{
    /// <summary>Порог «скоро завянет» по умолчанию, дней.</summary>
    public const int DefaultWarningDays = 3;

    /// <summary>Порог уценки по умолчанию, дней до конца срока.</summary>
    public const int DefaultDiscountDays = 2;

    /// <summary>Скидка уценки по умолчанию, процентов.</summary>
    public const int DefaultDiscountPercent = 20;

    /// <summary>Допустимый максимум порогов в днях.</summary>
    public const int MaxDays = 60;

    /// <summary>Допустимый максимум скидки, процентов.</summary>
    public const int MaxDiscountPercent = 90;

    public static ShelfPolicy Default => new(
        DefaultWarningDays, DefaultDiscountDays, DefaultDiscountPercent);

    /// <summary>
    /// Собирает политику из строк настроек: число в допустимом диапазоне —
    /// берётся, иначе (пусто, мусор, вне диапазона) — значение по умолчанию поля.
    /// </summary>
    public static ShelfPolicy From(string? warningDays, string? discountDays, string? discountPercent) =>
        new(
            ParseInt(warningDays, DefaultWarningDays, 0, MaxDays),
            ParseInt(discountDays, DefaultDiscountDays, 0, MaxDays),
            ParseInt(discountPercent, DefaultDiscountPercent, 0, MaxDiscountPercent));

    /// <summary>Собирает политику из хранилища настроек (ключи SettingsKeys).</summary>
    public static ShelfPolicy From(ISettingsRepository settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return From(
            settings.Get(SettingsKeys.WarningDays),
            settings.Get(SettingsKeys.DiscountDays),
            settings.Get(SettingsKeys.DiscountPercent));
    }

    private static int ParseInt(string? text, int fallback, int min, int max) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
        && value >= min
        && value <= max
            ? value
            : fallback;
}
