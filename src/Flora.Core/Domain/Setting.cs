namespace Flora.Core.Domain;

/// <summary>Настройка вида «ключ — значение».</summary>
public sealed class Setting
{
    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;
}
