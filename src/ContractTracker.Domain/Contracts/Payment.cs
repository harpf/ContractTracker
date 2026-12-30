using ContractTracker.Domain.Localization;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ContractTracker.Domain.Contracts;

public enum PaymentMethod
{
    Invoice,
    DirectDebit,
    CreditCard,
    DebitCard,
    PayPal,
    Other,
}

/// <summary>
/// Kartenangaben ohne vollständige Kartennummer und ohne Prüfcode. Gespeichert werden nur
/// Angaben, die zum Wiedererkennen und für die Ablaufwarnung nötig sind.
/// </summary>
public sealed record PaymentCard(string? Brand, string? Holder, string? LastFourDigits, int? ExpiryMonth, int? ExpiryYear)
{
    /// <summary>Letzter Tag, an dem die Karte gültig ist; leer, wenn das Ablaufdatum fehlt.</summary>
    public DateOnly? ValidUntil => ExpiryMonth is { } month && ExpiryYear is { } year && month is >= 1 and <= 12
        ? new DateOnly(year, month, DateTime.DaysInMonth(year, month))
        : null;

    public bool IsEmpty => string.IsNullOrWhiteSpace(Brand) && string.IsNullOrWhiteSpace(Holder)
        && string.IsNullOrWhiteSpace(LastFourDigits) && ExpiryMonth is null && ExpiryYear is null;

    public string Display => DisplayIn(TextCulture.Current);

    /// <summary>Anzeige in einer bestimmten Sprache, ohne vollständige Kartennummer.</summary>
    public string DisplayIn(CultureInfo culture)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(Brand))
        {
            parts.Add(Brand.Trim());
        }

        if (!string.IsNullOrWhiteSpace(LastFourDigits))
        {
            parts.Add($"•••• {LastFourDigits}");
        }

        if (ExpiryMonth is { } month && ExpiryYear is { } year)
        {
            parts.Add(DomainTexts.FormatIn(culture, "Card.ValidUntil", month.ToString("00", CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture)));
        }

        return parts.Count == 0 ? DomainTexts.GetIn("Card.Empty", culture) : string.Join(" · ", parts);
    }

    public IEnumerable<string> Validate()
    {
        if (!string.IsNullOrWhiteSpace(LastFourDigits) && !Regex.IsMatch(LastFourDigits.Trim(), "^[0-9]{4}$"))
        {
            yield return DomainTexts.Get("Card.Error.LastFour");
        }

        if (ExpiryMonth is { } month && month is < 1 or > 12)
        {
            yield return DomainTexts.Get("Card.Error.Month");
        }

        if (ExpiryYear is { } year && year is < 2000 or > 2100)
        {
            yield return DomainTexts.Get("Card.Error.Year");
        }

        if (ExpiryMonth.HasValue != ExpiryYear.HasValue)
        {
            yield return DomainTexts.Get("Card.Error.MonthAndYear");
        }
    }
}

public static class CardNumberGuard
{
    // 13 bis 19 Ziffern, auch mit Leerzeichen oder Bindestrichen gruppiert.
    private static readonly Regex Candidate = new(@"(?<!\d)(?:\d[ -]?){12,18}\d(?!\d)", RegexOptions.CultureInvariant);

    /// <summary>
    /// Erkennt vollständige Kartennummern (Luhn-Prüfsumme), damit sie nicht versehentlich
    /// in Notizen oder Zahlungsangaben gespeichert werden.
    /// </summary>
    public static bool ContainsCardNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (Match match in Candidate.Matches(text))
        {
            var digits = new string(match.Value.Where(char.IsAsciiDigit).ToArray());
            if (digits.Length is >= 13 and <= 19 && PassesLuhn(digits))
            {
                return true;
            }
        }

        return false;
    }

    private static bool PassesLuhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var index = digits.Length - 1; index >= 0; index--)
        {
            var value = digits[index] - '0';
            if (doubleIt)
            {
                value *= 2;
                if (value > 9)
                {
                    value -= 9;
                }
            }

            sum += value;
            doubleIt = !doubleIt;
        }

        return sum % 10 == 0;
    }
}
