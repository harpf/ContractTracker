using System;
using System.Collections.Generic;
using System.Linq;
using ContractTracker.Domain.Contracts;
using ContractTracker.Domain.Costs;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>
/// Oberflächentexte für Aufzählungen. Die Fachlogik arbeitet nur mit den Enum-Werten.
/// </summary>
public static class Labels
{
    public const string Open = "Noch offen";

    public static string Status(ContractStatus status) => status switch
    {
        ContractStatus.Draft => "Entwurf",
        ContractStatus.Active => "Aktiv",
        ContractStatus.Terminated => "Gekündigt",
        ContractStatus.Expired => "Ausgelaufen",
        ContractStatus.Archived => "Archiviert",
        _ => status.ToString(),
    };

    public static string Unit(TimeUnit unit) => unit switch
    {
        TimeUnit.Days => "Tage",
        TimeUnit.Weeks => "Wochen",
        TimeUnit.Months => "Monate",
        TimeUnit.Years => "Jahre",
        _ => unit.ToString(),
    };

    public static string Reference(NoticeReference? reference) => reference switch
    {
        NoticeReference.EndOfTerm => "zum Laufzeitende",
        NoticeReference.SpecificDate => "zu einem festen Datum",
        _ => Open,
    };

    public static string Renewal(RenewalType? renewal) => renewal switch
    {
        RenewalType.None => "Keine Verlängerung",
        RenewalType.Automatic => "Automatisch",
        RenewalType.ConfirmationRequired => "Nur nach Bestätigung",
        _ => Open,
    };

    public static string Tax(TaxTreatment treatment) => treatment switch
    {
        TaxTreatment.Gross => "Brutto",
        TaxTreatment.Net => "Netto",
        _ => "Nicht angegeben",
    };

    public static string Interval(BillingInterval interval) => interval switch
    {
        BillingInterval.OneTime => "Einmalig",
        BillingInterval.Monthly => "Monatlich",
        BillingInterval.Quarterly => "Quartalsweise",
        BillingInterval.HalfYearly => "Halbjährlich",
        BillingInterval.Yearly => "Jährlich",
        BillingInterval.PerEvent => "Je Ereignis",
        _ => interval.ToString(),
    };

    public static string Date(DateOnly date) => date.ToString("ddd, dd.MM.yyyy", System.Globalization.CultureInfo.GetCultureInfo("de-CH"));

    /// <summary>Kurztext zum Kündigungstermin für Listen; Status nie nur über Farbe.</summary>
    public static string DeadlineSummary(NoticeDeadlineResult result, DateOnly today)
    {
        switch (result.Kind)
        {
            case NoticeDeadlineKind.Incomplete:
                return $"⚠ Unvollständig – fehlt: {string.Join(", ", result.MissingFields)}";
            case NoticeDeadlineKind.Contradictory:
                return "⚠ Widersprüchliche Angaben";
            case NoticeDeadlineKind.NotApplicable:
                return "– Keine Kündigung nötig";
        }

        var deadline = result.Deadline!.Value;
        var days = result.DaysRemaining(today)!.Value;
        var manual = result.Kind == NoticeDeadlineKind.Manual ? " (manuell)" : string.Empty;
        return days switch
        {
            < 0 => $"⛔ Überfällig seit {-days} {(days == -1 ? "Tag" : "Tagen")} – {Date(deadline)}{manual}",
            0 => $"⏰ Heute – {Date(deadline)}{manual}",
            1 => $"⏰ Morgen – {Date(deadline)}{manual}",
            _ => $"📅 In {days} Tagen – {Date(deadline)}{manual}",
        };
    }

    public static IReadOnlyList<SelectionOption<T>> Options<T>(Func<T, string> label)
        where T : struct, Enum =>
        Enum.GetValues<T>().Select(value => new SelectionOption<T>(value, label(value))).ToArray();

    public static IReadOnlyList<SelectionOption<T?>> OptionalOptions<T>(Func<T?, string> label)
        where T : struct, Enum =>
        new[] { new SelectionOption<T?>(null, Open) }
            .Concat(Enum.GetValues<T>().Select(value => new SelectionOption<T?>(value, label(value))))
            .ToArray();
}

/// <summary>
/// Auswahlwert für ComboBoxen: Die Logik arbeitet mit <see cref="Value"/>, angezeigt
/// wird <see cref="Label"/>.
/// </summary>
public sealed record SelectionOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
