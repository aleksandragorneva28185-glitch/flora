namespace Flora.Core.Domain;

/// <summary>Ключи настроек приложения.</summary>
public static class SettingsKeys
{
    /// <summary>Порог предупреждения «скоро завянет», дней.</summary>
    public const string WarningDays = "warning_days";

    /// <summary>Порог уценки: за сколько дней до конца срока партия уценивается.</summary>
    public const string DiscountDays = "discount_days";

    /// <summary>Размер скидки при уценке, процентов.</summary>
    public const string DiscountPercent = "discount_percent";
}
