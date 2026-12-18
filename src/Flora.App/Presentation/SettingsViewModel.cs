using System.Globalization;
using Flora.Core.Data;
using Flora.Core.Domain;
using Flora.Core.Engines;

namespace Flora.App.Presentation;

/// <summary>
/// Окно настроек (ФТ-7.4): порог предупреждения о завядании, порог
/// уценки и размер скидки (ключи SettingsKeys); сохранение — с проверкой
/// диапазонов. «Удалить все данные» — полное удаление данных после
/// подтверждения (IDataResetRepository). Норматив — finance-rules.md,
/// раздел 4.
/// </summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsRepository _settings;
    private readonly IDataResetRepository _dataReset;
    private readonly IDialogService _dialogs;

    private string _warningDaysText = string.Empty;
    private string _discountDaysText = string.Empty;
    private string _discountPercentText = string.Empty;
    private string _validationSummary = string.Empty;
    private string _successMessage = string.Empty;

    public SettingsViewModel(
        ISettingsRepository settings,
        IDataResetRepository dataReset,
        IDialogService dialogs)
    {
        _settings = settings;
        _dataReset = dataReset;
        _dialogs = dialogs;

        SaveCommand = new RelayCommand(Save);
        DeleteAllCommand = new RelayCommand(DeleteAll);
        DefaultsCommand = new RelayCommand(UseDefaults);

        Reload();
    }

    public string WarningDaysText
    {
        get => _warningDaysText;
        set => SetProperty(ref _warningDaysText, value);
    }

    public string DiscountDaysText
    {
        get => _discountDaysText;
        set => SetProperty(ref _discountDaysText, value);
    }

    public string DiscountPercentText
    {
        get => _discountPercentText;
        set => SetProperty(ref _discountPercentText, value);
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetProperty(ref _validationSummary, value);
    }

    public string SuccessMessage
    {
        get => _successMessage;
        private set => SetProperty(ref _successMessage, value);
    }

    public RelayCommand SaveCommand { get; }

    public RelayCommand DeleteAllCommand { get; }

    /// <summary>Подставить значения по умолчанию (3 дня / 2 дня / 20 %) без сохранения.</summary>
    public RelayCommand DefaultsCommand { get; }

    public void Reload()
    {
        ShelfPolicy policy = ShelfPolicy.From(_settings);
        WarningDaysText = policy.WarningDays.ToString(CultureInfo.InvariantCulture);
        DiscountDaysText = policy.DiscountDays.ToString(CultureInfo.InvariantCulture);
        DiscountPercentText = policy.DiscountPercent.ToString(CultureInfo.InvariantCulture);
    }

    private void UseDefaults()
    {
        WarningDaysText = ShelfPolicy.DefaultWarningDays.ToString(CultureInfo.InvariantCulture);
        DiscountDaysText = ShelfPolicy.DefaultDiscountDays.ToString(CultureInfo.InvariantCulture);
        DiscountPercentText = ShelfPolicy.DefaultDiscountPercent.ToString(CultureInfo.InvariantCulture);
        ValidationSummary = string.Empty;
        SuccessMessage = string.Empty;
    }

    private void Save()
    {
        if (!int.TryParse(
                WarningDaysText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int warning)
            || warning < 0 || warning > ShelfPolicy.MaxDays)
        {
            ValidationSummary = $"Порог предупреждения — целое число от 0 до {ShelfPolicy.MaxDays} дней.";
            SuccessMessage = string.Empty;
            return;
        }

        if (!int.TryParse(
                DiscountDaysText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int discountDays)
            || discountDays < 0 || discountDays > ShelfPolicy.MaxDays)
        {
            ValidationSummary = $"Порог уценки — целое число от 0 до {ShelfPolicy.MaxDays} дней.";
            SuccessMessage = string.Empty;
            return;
        }

        if (!int.TryParse(
                DiscountPercentText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent)
            || percent < 0 || percent > ShelfPolicy.MaxDiscountPercent)
        {
            ValidationSummary = $"Скидка — целое число от 0 до {ShelfPolicy.MaxDiscountPercent} %.";
            SuccessMessage = string.Empty;
            return;
        }

        _settings.Set(SettingsKeys.WarningDays, warning.ToString(CultureInfo.InvariantCulture));
        _settings.Set(SettingsKeys.DiscountDays, discountDays.ToString(CultureInfo.InvariantCulture));
        _settings.Set(SettingsKeys.DiscountPercent, percent.ToString(CultureInfo.InvariantCulture));
        ValidationSummary = string.Empty;
        SuccessMessage = "Настройки сохранены.";
    }

    private void DeleteAll()
    {
        if (!_dialogs.Confirm("Удалить все данные без возможности восстановления?"))
        {
            return;
        }

        _dataReset.ResetAll();
        ValidationSummary = string.Empty;
        SuccessMessage = "Все данные удалены.";
        Reload();
    }
}
