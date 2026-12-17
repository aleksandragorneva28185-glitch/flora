using System.Globalization;

namespace Flora.App.Presentation;

/// <summary>
/// Единственная точка перевода копеек в рубли для интерфейса.
/// Все суммы в коде — целые копейки (long); рубли, разделители разрядов
/// и знак рубля появляются только здесь. Группировка — неразрывный
/// пробел (U+00A0), минус — типографский (U+2212).
/// </summary>
public static class MoneyText
{
    public const string Minus = "\u2212";

    public static string Format(long kopecks)
    {
        // Модуль считается без Math.Abs: -long.MinValue в long не помещается,
        // поэтому для отрицательных — (ulong)(-k - 1) + 1, переполнения нет.
        ulong abs = kopecks < 0 ? (ulong)(-(kopecks + 1)) + 1 : (ulong)kopecks;
        ulong rubles = abs / 100;
        int cents = (int)(abs % 100);
        string rublesText = rubles
            .ToString("N0", CultureInfo.InvariantCulture)
            .Replace(',', '\u00A0');
        string sign = kopecks < 0 ? Minus : string.Empty;
        return $"{sign}{rublesText},{cents:00} ₽";
    }
}
