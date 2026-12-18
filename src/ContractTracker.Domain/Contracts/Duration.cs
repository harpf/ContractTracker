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

    public override string ToString() => Unit switch
    {
        TimeUnit.Days => Value == 1 ? "1 Tag" : $"{Value.ToString(CultureInfo.InvariantCulture)} Tage",
        TimeUnit.Weeks => Value == 1 ? "1 Woche" : $"{Value.ToString(CultureInfo.InvariantCulture)} Wochen",
        TimeUnit.Months => Value == 1 ? "1 Monat" : $"{Value.ToString(CultureInfo.InvariantCulture)} Monate",
        TimeUnit.Years => Value == 1 ? "1 Jahr" : $"{Value.ToString(CultureInfo.InvariantCulture)} Jahre",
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
