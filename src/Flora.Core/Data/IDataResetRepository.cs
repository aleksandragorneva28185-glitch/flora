namespace Flora.Core.Data;

/// <summary>
/// Полное удаление данных (ФТ-7.4): все таблицы очищаются без
/// возможности восстановления. Используется кнопкой «Удалить все данные»
/// в окне настроек после подтверждения.
/// </summary>
public interface IDataResetRepository
{
    void ResetAll();
}
