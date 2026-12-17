using System.Globalization;

namespace Flora.Core.Engines;

/// <summary>
/// Разбор суммы из пользовательского ввода в целые копейки.
/// Принимает рубли с запятой или точкой («150,50», «150.50»),
/// целые рубли («150») и пробелы-разделители тысяч в целой части
/// («1 000,00», «12 345»): первая группа — 1–3 цифры, следующие —
/// ровно по 3. Пробелы в другом месте («1 2 3», «1 0000», «1,5 0») —
/// отказ: это не число, а мусор. Отрицательные суммы, пустая строка
/// и мусор — отказ (false): цены и суммы в справочниках неотрицательны.
/// Округление — до копейки, половина от нуля вверх.
/// </summary>
public static class MoneyParser
{
    public static bool TryParse(string? text, out long kopecks)
    {
        kopecks = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string s = text.Trim();

        // Пробелы (обычный и неразрывный) допустимы только как
        // разделители тысяч в целой части: «1 000», «12 345».
        int separator = s.IndexOfAny(new[] { ',', '.' });
        string integerPart = separator < 0 ? s : s[..separator];
        string fractionPart = separator < 0 ? string.Empty : s[separator..];

        if (fractionPart.Contains(' ') || fractionPart.Contains('\u00A0'))
        {
            return false;
        }

        if (integerPart.Contains(' ') || integerPart.Contains('\u00A0'))
        {
            string[] groups = integerPart.Split(new[] { ' ', '\u00A0' });
            if (groups[0].Length is < 1 or > 3)
            {
                return false;
            }

            for (int i = 1; i < groups.Length; i++)
            {
                if (groups[i].Length != 3)
                {
                    return false;
                }
            }

            integerPart = string.Concat(groups);
        }

        string normalized = integerPart + fractionPart.Replace(',', '.');

        if (normalized.StartsWith('-'))
        {
            return false;
        }

        if (!decimal.TryParse(
                normalized,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out decimal rubles))
        {
            return false;
        }

        if (rubles < 0)
        {
            return false;
        }

        decimal kop = Math.Round(rubles * 100m, 0, MidpointRounding.AwayFromZero);
        if (kop > long.MaxValue)
        {
            return false;
        }

        kopecks = (long)kop;
        return true;
    }
}
