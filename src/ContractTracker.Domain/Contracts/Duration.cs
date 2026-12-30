using ContractTracker.Domain.Localization;
using System.Globalization;

namespace ContractTracker.Domain.Contracts;

/// <summary>
/// Zeitraum in Kalendereinheiten. Monate und Jahre sind keine feste Zahl von Tagen.
/// </summary>
public readonly record struct Duration
{
    public Duration(int value, TimeUnit unit)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Der Zeitraum muss grösser als null sein.");
        }

        if (!Enum.IsDefined(unit))
        {
            throw new ArgumentOutOfRangeException(nameof(unit));
        }

        Value = value;
        Unit = unit;
    }

    public int Value { get; }
    public TimeUnit Unit { get; }

    /// <summary>
    /// Ende eines Zeitraums, der am <paramref name="start"/> beginnt (einschliesslich).
    /// Beispiel: 01.07. plus 6 Monate endet am 31.12.
    /// </summary>
    public DateOnly EndOfPeriodStartingOn(DateOnly start) => Shift(start, Value).AddDays(-1);

    /// <summary>
    /// Beginn eines Zeitraums, der am <paramref name="end"/> endet (einschliesslich).
    /// Beispiel: 3 Monate, die am 31.12. enden, beginnen am 01.10.
    /// </summary>
    public DateOnly StartOfPeriodEndingOn(DateOnly end) => Shift(end.AddDays(1), -Value);

    public override string ToString() => ToText(TextCulture.Current);

    /// <summary>Darstellung in einer bestimmten Sprache, z. B. „3 Monate" oder „3 months".</summary>
    public string ToText(CultureInfo culture) => Unit switch
    {
        TimeUnit.Days => DomainTexts.FormatIn(culture, Value == 1 ? "Duration.Day" : "Duration.Days", Value),
        TimeUnit.Weeks => DomainTexts.FormatIn(culture, Value == 1 ? "Duration.Week" : "Duration.Weeks", Value),
        TimeUnit.Months => DomainTexts.FormatIn(culture, Value == 1 ? "Duration.Month" : "Duration.Months", Value),
        TimeUnit.Years => DomainTexts.FormatIn(culture, Value == 1 ? "Duration.Year" : "Duration.Years", Value),
        _ => $"{Value.ToString(CultureInfo.InvariantCulture)} {Unit}",
    };

    private DateOnly Shift(DateOnly date, int amount) => Unit switch
    {
        TimeUnit.Days => date.AddDays(amount),
        TimeUnit.Weeks => date.AddDays(amount * 7),
        TimeUnit.Months => date.AddMonths(amount),
        TimeUnit.Years => date.AddYears(amount),
        _ => throw new InvalidOperationException($"Unbekannte Zeiteinheit {Unit}."),
    };
}
