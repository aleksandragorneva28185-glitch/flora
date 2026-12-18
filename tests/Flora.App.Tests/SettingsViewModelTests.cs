using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Окно настроек (ФТ-7.4): загрузка порогов из хранилища, сохранение
/// с проверкой диапазонов (порог предупреждения и уценки — 0–60 дней,
/// скидка — 0–90 %), значения по умолчанию, полное удаление данных
/// только после подтверждения.
/// </summary>
public class SettingsViewModelTests
{
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeDataResetRepository _dataReset = new();
    private readonly FakeDialogService _dialogs = new();

    private SettingsViewModel Create() => new(_settings, _dataReset, _dialogs);

    [Fact]
    public void Constructor_LoadsDefaults_WhenSettingsAreEmpty()
    {
        SettingsViewModel viewModel = Create();

        Assert.Equal("3", viewModel.WarningDaysText);
        Assert.Equal("2", viewModel.DiscountDaysText);
        Assert.Equal("20", viewModel.DiscountPercentText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
    }

    [Fact]
    public void Constructor_LoadsStoredValues_AndInvalidValuesFallBackToDefaultsPerField()
    {
        _settings.Values[SettingsKeys.WarningDays] = "5";
        _settings.Values[SettingsKeys.DiscountDays] = "мусор";
        _settings.Values[SettingsKeys.DiscountPercent] = "35";

        SettingsViewModel viewModel = Create();

        Assert.Equal("5", viewModel.WarningDaysText);
        Assert.Equal("2", viewModel.DiscountDaysText);
        Assert.Equal("35", viewModel.DiscountPercentText);
    }

    [Fact]
    public void Save_Valid_PersistsKeysWithTrimmedValues_AndShowsSuccess()
    {
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = " 7 ";
        viewModel.DiscountDaysText = " 4";
        viewModel.DiscountPercentText = "15 ";

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal("Настройки сохранены.", viewModel.SuccessMessage);
        Assert.Equal("7", _settings.Values[SettingsKeys.WarningDays]);
        Assert.Equal("4", _settings.Values[SettingsKeys.DiscountDays]);
        Assert.Equal("15", _settings.Values[SettingsKeys.DiscountPercent]);
    }

    [Fact]
    public void Save_BoundaryValues_Accepted()
    {
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "0";
        viewModel.DiscountDaysText = "60";
        viewModel.DiscountPercentText = "90";

        viewModel.SaveCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal("Настройки сохранены.", viewModel.SuccessMessage);
        Assert.Equal("0", _settings.Values[SettingsKeys.WarningDays]);
        Assert.Equal("60", _settings.Values[SettingsKeys.DiscountDays]);
        Assert.Equal("90", _settings.Values[SettingsKeys.DiscountPercent]);
    }

    [Fact]
    public void Save_InvalidWarningDays_ShowsExactError_AndPersistsNothing()
    {
        _settings.Values[SettingsKeys.WarningDays] = "5";
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "61";

        viewModel.SaveCommand.Execute(null);

        Assert.Equal("Порог предупреждения — целое число от 0 до 60 дней.", viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
        Assert.Equal("5", _settings.Values[SettingsKeys.WarningDays]);

        viewModel.WarningDaysText = "-1";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Порог предупреждения — целое число от 0 до 60 дней.", viewModel.ValidationSummary);

        viewModel.WarningDaysText = "три";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Порог предупреждения — целое число от 0 до 60 дней.", viewModel.ValidationSummary);
        Assert.Equal("5", _settings.Values[SettingsKeys.WarningDays]);
    }

    [Fact]
    public void Save_InvalidDiscountDays_ShowsExactError_AndPersistsNothing()
    {
        SettingsViewModel viewModel = Create();
        viewModel.DiscountDaysText = "61";

        viewModel.SaveCommand.Execute(null);

        Assert.Equal("Порог уценки — целое число от 0 до 60 дней.", viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
        Assert.Empty(_settings.Values);

        viewModel.DiscountDaysText = "-5";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Порог уценки — целое число от 0 до 60 дней.", viewModel.ValidationSummary);
        Assert.Empty(_settings.Values);
    }

    [Fact]
    public void Save_InvalidDiscountPercent_ShowsExactError_AndPersistsNothing()
    {
        SettingsViewModel viewModel = Create();
        viewModel.DiscountPercentText = "91";

        viewModel.SaveCommand.Execute(null);

        Assert.Equal("Скидка — целое число от 0 до 90 %.", viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
        Assert.Empty(_settings.Values);

        viewModel.DiscountPercentText = "-1";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Скидка — целое число от 0 до 90 %.", viewModel.ValidationSummary);

        viewModel.DiscountPercentText = "20%";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Скидка — целое число от 0 до 90 %.", viewModel.ValidationSummary);
        Assert.Empty(_settings.Values);
    }

    [Fact]
    public void DefaultsCommand_FillsDefaults_WithoutPersisting_AndClearsMessages()
    {
        _settings.Values[SettingsKeys.WarningDays] = "5";
        _settings.Values[SettingsKeys.DiscountDays] = "4";
        _settings.Values[SettingsKeys.DiscountPercent] = "15";
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "10";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Настройки сохранены.", viewModel.SuccessMessage);

        viewModel.DefaultsCommand.Execute(null);

        Assert.Equal("3", viewModel.WarningDaysText);
        Assert.Equal("2", viewModel.DiscountDaysText);
        Assert.Equal("20", viewModel.DiscountPercentText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
        // Сохранённые значения не изменились — по умолчанию только поля формы.
        Assert.Equal("10", _settings.Values[SettingsKeys.WarningDays]);
        Assert.Equal("4", _settings.Values[SettingsKeys.DiscountDays]);
        Assert.Equal("15", _settings.Values[SettingsKeys.DiscountPercent]);
    }

    [Fact]
    public void DeleteAll_NotConfirmed_DoesNotReset_AndShowsNoSuccess()
    {
        _dialogs.ConfirmResult = false;
        SettingsViewModel viewModel = Create();

        viewModel.DeleteAllCommand.Execute(null);

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Equal("Удалить все данные без возможности восстановления?", _dialogs.LastConfirmMessage);
        Assert.Equal(0, _dataReset.ResetCalls);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
    }

    [Fact]
    public void DeleteAll_Confirmed_ResetsData_ReloadsForm_AndShowsSuccess()
    {
        _settings.Values[SettingsKeys.WarningDays] = "7";
        _settings.Values[SettingsKeys.DiscountDays] = "4";
        _settings.Values[SettingsKeys.DiscountPercent] = "15";
        _dialogs.ConfirmResult = true;
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "мусор";

        viewModel.DeleteAllCommand.Execute(null);

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Equal(1, _dataReset.ResetCalls);
        Assert.Equal("Все данные удалены.", viewModel.SuccessMessage);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        // Форма перечитана из хранилища.
        Assert.Equal("7", viewModel.WarningDaysText);
        Assert.Equal("4", viewModel.DiscountDaysText);
        Assert.Equal("15", viewModel.DiscountPercentText);
    }
}
