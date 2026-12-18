using System.Globalization;
using System.Text.RegularExpressions;

namespace ContractTracker.Application.Formatting;

public static partial class NumberFormatService
{
    private const char SwissGroupSeparator = '’';
    private const char SwissGroupSeparatorKeyboard = '\'';

    private static readonly CultureInfo SwissCulture = CreateSwissCulture();
    private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");

    public static string FormatMoney(
        decimal amount,
        string currencyCode,
        NumberFormatPreference preference)
    {
        var value = amount.ToString("N2", GetCulture(preference));
        var currency = currencyCode.Trim().ToUpperInvariant();

        return preference == NumberFormatPreference.Switzerland
            ? $"{currency} {value}"
            : $"{value} {currency}";
    }

    /// <summary>
    /// Liest einen Dezimalwert streng im gewählten Format. Tausendertrennzeichen sind nur
    /// in Dreiergruppen erlaubt, damit etwa „79.90" im deutschen Format nicht still als
    /// 7990 gelesen wird.
    /// </summary>
    public static bool TryParseDecimal(
        string? input,
        NumberFormatPreference preference,
        out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var trimmed = input.Trim();
        string normalized;

        switch (preference)
        {
            case NumberFormatPreference.Switzerland:
                // Auf der Tastatur wird meist das gerade Apostroph getippt.
                trimmed = trimmed.Replace(SwissGroupSeparatorKeyboard, SwissGroupSeparator);
                if (!SwissNumberPattern().IsMatch(trimmed))
                {
                    return false;
                }

                normalized = trimmed.Replace(SwissGroupSeparator.ToString(), string.Empty, StringComparison.Ordinal);
                break;

            case NumberFormatPreference.Germany:
                if (!GermanNumberPattern().IsMatch(trimmed))
                {
                    return false;
                }

                normalized = trimmed
                    .Replace(".", string.Empty, StringComparison.Ordinal)
                    .Replace(',', '.');
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(preference));
        }

        return decimal.TryParse(
            normalized,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out value);
    }

    private static CultureInfo GetCulture(NumberFormatPreference preference)
    {
        return preference switch
        {
            NumberFormatPreference.Switzerland => SwissCulture,
            NumberFormatPreference.Germany => GermanCulture,
            _ => throw new ArgumentOutOfRangeException(nameof(preference)),
        };
    }

    private static CultureInfo CreateSwissCulture()
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("de-CH").Clone();
        culture.NumberFormat.NumberGroupSeparator = SwissGroupSeparator.ToString();
        culture.NumberFormat.NumberDecimalSeparator = ".";
        return CultureInfo.ReadOnly(culture);
    }

    // Entweder ohne Gruppierung oder mit korrekten Dreiergruppen; Dezimalpunkt optional.
    [GeneratedRegex(@"^-?(\d+|\d{1,3}(’\d{3})+)(\.\d+)?$")]
    private static partial Regex SwissNumberPattern();

    [GeneratedRegex(@"^-?(\d+|\d{1,3}(\.\d{3})+)(,\d+)?$")]
    private static partial Regex GermanNumberPattern();
}
