namespace Flora.Core.Domain;

/// <summary>Исход удаления справочной записи.</summary>
public enum DeleteOutcome
{
    /// <summary>Удалено.</summary>
    Deleted,

    /// <summary>Удаление невозможно: запись используется.</summary>
    InUse,

    /// <summary>Запись не найдена.</summary>
    NotFound,
}

/// <summary>
/// Результат удаления: удалено, используется или не найдено.
/// Причина отказа — часть контракта: интерфейс показывает её
/// пользователю как есть.
/// </summary>
public sealed record DeleteResult(DeleteOutcome Outcome, string? Reason = null)
{
    public bool Deleted => Outcome == DeleteOutcome.Deleted;

    public static DeleteResult Ok() => new(DeleteOutcome.Deleted);

    public static DeleteResult InUse(string reason) => new(DeleteOutcome.InUse, reason);

    public static DeleteResult NotFound() => new(DeleteOutcome.NotFound);
}
