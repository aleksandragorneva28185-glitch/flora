using Flora.App.Presentation;
using Flora.Core.Domain;
using Xunit;

namespace Flora.App.Tests;

/// <summary>
/// Контракт SettingsViewModel шага 9: загрузка с умолчаниями по полям,
/// валидация и сохранение настроек, «По умолчанию» без записи,
/// полное удаление данных с подтверждением и сообщениями.
/// </summary>
public class SettingsViewModelContractTests
{
    private readonly FakeSettingsRepository _settings = new();
    private readonly FakeDataResetRepository _dataReset = new();
    private readonly FakeDialogService _dialogs = new();

    private SettingsViewModel Create() =>
        new(_settings, _dataReset, _dialogs);

    [Fact]
    public void Constructor_NoSavedKeys_LoadsDefaults()
    {
        SettingsViewModel viewModel = Create();

        Assert.Equal("3", viewModel.WarningDaysText);
        Assert.Equal("2", viewModel.DiscountDaysText);
        Assert.Equal("20", viewModel.DiscountPercentText);
    }

    [Fact]
    public void Constructor_GarbageField_FallsBackOnlyThatField()
    {
        _settings.Values[SettingsKeys.WarningDays] = "5";
        _settings.Values[SettingsKeys.DiscountDays] = "abc";
        _settings.Values[SettingsKeys.DiscountPercent] = "35";

        SettingsViewModel viewModel = Create();

        Assert.Equal("5", viewModel.WarningDaysText);
        Assert.Equal("2", viewModel.DiscountDaysText);
        Assert.Equal("35", viewModel.DiscountPercentText);
    }

    [Fact]
    public void Constructor_OutOfRangeFields_FallBackOnlyThoseFields()
    {
        _settings.Values[SettingsKeys.WarningDays] = "61";
        _settings.Values[SettingsKeys.DiscountDays] = "5";
        _settings.Values[SettingsKeys.DiscountPercent] = "91";

        SettingsViewModel viewModel = Create();

        Assert.Equal("3", viewModel.WarningDaysText);
        Assert.Equal("5", viewModel.DiscountDaysText);
        Assert.Equal("20", viewModel.DiscountPercentText);
    }

    [Fact]
    public void Save_ValidValues_TrimsAndWritesIntegerStrings()
    {
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = " 5 ";
        viewModel.DiscountDaysText = " 4 ";
        viewModel.DiscountPercentText = " 15 ";

        viewModel.SaveCommand.Execute(null);

        Assert.Equal("5", _settings.Values[SettingsKeys.WarningDays]);
        Assert.Equal("4", _settings.Values[SettingsKeys.DiscountDays]);
        Assert.Equal("15", _settings.Values[SettingsKeys.DiscountPercent]);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal("Настройки сохранены.", viewModel.SuccessMessage);
    }

    [Fact]
    public void Save_BoundaryValues_ZeroAndMaximumAreAccepted()
    {
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "0";
        viewModel.DiscountDaysText = "0";
        viewModel.DiscountPercentText = "0";
        viewModel.SaveCommand.Execute(null);

        Assert.Equal("0", _settings.Values[SettingsKeys.WarningDays]);
        Assert.Equal("0", _settings.Values[SettingsKeys.DiscountDays]);
        Assert.Equal("0", _settings.Values[SettingsKeys.DiscountPercent]);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);

        viewModel.WarningDaysText = "60";
        viewModel.DiscountDaysText = "60";
        viewModel.DiscountPercentText = "90";
        viewModel.SaveCommand.Execute(null);

        Assert.Equal("60", _settings.Values[SettingsKeys.WarningDays]);
        Assert.Equal("60", _settings.Values[SettingsKeys.DiscountDays]);
        Assert.Equal("90", _settings.Values[SettingsKeys.DiscountPercent]);
        Assert.Equal("Настройки сохранены.", viewModel.SuccessMessage);
    }

    [Fact]
    public void Save_InvalidWarning_ShowsExactErrorAndWritesNothing()
    {
        SettingsViewModel viewModel = Create();
        viewModel.DiscountDaysText = "2";
        viewModel.DiscountPercentText = "20";

        foreach (string bad in new[] { string.Empty, "abc", "-1", "61" })
        {
            viewModel.WarningDaysText = bad;
            viewModel.SaveCommand.Execute(null);

            Assert.Equal(
                "Порог предупреждения — целое число от 0 до 60 дней.",
                viewModel.ValidationSummary);
            Assert.Equal(string.Empty, viewModel.SuccessMessage);
            Assert.Empty(_settings.Values);
        }
    }

    [Fact]
    public void Save_InvalidDiscountDays_ShowsExactErrorAndWritesNothing()
    {
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "3";
        viewModel.DiscountPercentText = "20";

        foreach (string bad in new[] { string.Empty, "abc", "-1", "61" })
        {
            viewModel.DiscountDaysText = bad;
            viewModel.SaveCommand.Execute(null);

            Assert.Equal(
                "Порог уценки — целое число от 0 до 60 дней.",
                viewModel.ValidationSummary);
            Assert.Equal(string.Empty, viewModel.SuccessMessage);
            Assert.Empty(_settings.Values);
        }
    }

    [Fact]
    public void Save_InvalidDiscountPercent_ShowsExactErrorAndWritesNothing()
    {
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "3";
        viewModel.DiscountDaysText = "2";

        foreach (string bad in new[] { string.Empty, "abc", "-1", "91" })
        {
            viewModel.DiscountPercentText = bad;
            viewModel.SaveCommand.Execute(null);

            Assert.Equal(
                "Скидка — целое число от 0 до 90 %.",
                viewModel.ValidationSummary);
            Assert.Equal(string.Empty, viewModel.SuccessMessage);
            Assert.Empty(_settings.Values);
        }
    }

    [Fact]
    public void DefaultsCommand_SetsDefaults_ClearsMessages_AndDoesNotWrite()
    {
        _settings.Values[SettingsKeys.WarningDays] = "5";
        _settings.Values[SettingsKeys.DiscountDays] = "4";
        _settings.Values[SettingsKeys.DiscountPercent] = "15";
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "1";
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Настройки сохранены.", viewModel.SuccessMessage);

        viewModel.DefaultsCommand.Execute(null);

        Assert.Equal("3", viewModel.WarningDaysText);
        Assert.Equal("2", viewModel.DiscountDaysText);
        Assert.Equal("20", viewModel.DiscountPercentText);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
        Assert.Equal("1", _settings.Values[SettingsKeys.WarningDays]);
        Assert.Equal("4", _settings.Values[SettingsKeys.DiscountDays]);
        Assert.Equal("15", _settings.Values[SettingsKeys.DiscountPercent]);
    }

    [Fact]
    public void DeleteAll_ConfirmFalse_DoesNotResetAndKeepsSuccessMessage()
    {
        SettingsViewModel viewModel = Create();
        viewModel.SaveCommand.Execute(null);
        Assert.Equal("Настройки сохранены.", viewModel.SuccessMessage);
        _dialogs.ConfirmResult = false;

        viewModel.DeleteAllCommand.Execute(null);

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Equal("Удалить все данные без возможности восстановления?", _dialogs.LastConfirmMessage);
        Assert.Equal(0, _dataReset.ResetCalls);
        Assert.Equal("Настройки сохранены.", viewModel.SuccessMessage);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
    }

    [Fact]
    public void DeleteAll_ConfirmFalse_DoesNotResetAndKeepsValidationError()
    {
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "abc";
        viewModel.SaveCommand.Execute(null);
        string previousError = viewModel.ValidationSummary;
        _dialogs.ConfirmResult = false;

        viewModel.DeleteAllCommand.Execute(null);

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Equal("Удалить все данные без возможности восстановления?", _dialogs.LastConfirmMessage);
        Assert.Equal(0, _dataReset.ResetCalls);
        Assert.Equal(previousError, viewModel.ValidationSummary);
        Assert.Equal(string.Empty, viewModel.SuccessMessage);
    }

    [Fact]
    public void DeleteAll_ConfirmTrue_ResetsOnce_ShowsMessages_AndReloadsFields()
    {
        _settings.Values[SettingsKeys.WarningDays] = "5";
        _settings.Values[SettingsKeys.DiscountDays] = "4";
        _settings.Values[SettingsKeys.DiscountPercent] = "15";
        SettingsViewModel viewModel = Create();
        viewModel.WarningDaysText = "1";
        viewModel.DiscountDaysText = "1";
        viewModel.DiscountPercentText = "1";
        _dialogs.ConfirmResult = true;

        viewModel.DeleteAllCommand.Execute(null);

        Assert.Equal(1, _dialogs.ConfirmCalls);
        Assert.Equal("Удалить все данные без возможности восстановления?", _dialogs.LastConfirmMessage);
        Assert.Equal(1, _dataReset.ResetCalls);
        Assert.Equal(string.Empty, viewModel.ValidationSummary);
        Assert.Equal("Все данные удалены.", viewModel.SuccessMessage);
        Assert.Equal("5", viewModel.WarningDaysText);
        Assert.Equal("4", viewModel.DiscountDaysText);
        Assert.Equal("15", viewModel.DiscountPercentText);
    }
}
