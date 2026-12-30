using System;
using System.Collections.Generic;
using System.Linq;
using ContractTracker.Domain.Contracts;
using ContractTracker.Desktop.Localization;
using ContractTracker.Domain.Costs;
using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>
/// Oberflächentexte für Aufzählungen. Die Fachlogik arbeitet nur mit den Enum-Werten.
/// </summary>
public static class Labels
{
    public static string Open => DesktopTexts.Get("Common_NotSet");

    public static string Status(ContractStatus status) => status switch
    {
        ContractStatus.Draft => DomainTexts.Get("Status.Draft"),
        ContractStatus.Active => DomainTexts.Get("Status.Active"),
        ContractStatus.Terminated => DomainTexts.Get("Status.Terminated"),
        ContractStatus.Expired => DomainTexts.Get("Status.Expired"),
        ContractStatus.Archived => DomainTexts.Get("Status.Archived"),
        _ => status.ToString(),
    };

    public static string Unit(TimeUnit unit) => DesktopTexts.Get($"Unit_{unit}");

    public static string Reference(NoticeReference? reference) =>
        reference is { } value ? DesktopTexts.Get($"Reference_{value}") : Open;

    public static string Renewal(RenewalType? renewal) =>
        renewal is { } value ? DesktopTexts.Get($"Renewal_{value}") : Open;

    public static string Payment(PaymentMethod? method) =>
        method is { } value ? DesktopTexts.Get($"Payment_{value}") : Open;

    public static string Tax(TaxTreatment treatment) => DesktopTexts.Get($"Tax_{treatment}");

    public static string Interval(BillingInterval interval) => DesktopTexts.Get($"Interval_{interval}");

    /// <summary>Datum mit Wochentag in der App-Sprache.</summary>
    public static string Date(DateOnly date) => TextCulture.FormatDate(date);

    /// <summary>Kurztext zum Kündigungstermin für Listen; Status nie nur über Farbe.</summary>
    public static string DeadlineSummary(NoticeDeadlineResult result, DateOnly today)
    {
        switch (result.Kind)
        {
            case NoticeDeadlineKind.Incomplete:
                return DesktopTexts.Format("Deadline_Incomplete", string.Join(", ", result.MissingFields));
            case NoticeDeadlineKind.Contradictory:
                return DesktopTexts.Get("Deadline_Contradictory");
            case NoticeDeadlineKind.NotApplicable:
                return DesktopTexts.Get("Deadline_NotApplicable");
        }

        var deadline = result.Deadline!.Value;
        var days = result.DaysRemaining(today)!.Value;
        var manual = result.Kind == NoticeDeadlineKind.Manual ? DesktopTexts.Get("Deadline_ManualSuffix") : string.Empty;
        return days switch
        {
            -1 => DesktopTexts.Format("Deadline_OverdueDay", Date(deadline), manual),
            < 0 => DesktopTexts.Format("Deadline_OverdueDays", -days, Date(deadline), manual),
            0 => DesktopTexts.Format("Deadline_Today", Date(deadline), manual),
            1 => DesktopTexts.Format("Deadline_Tomorrow", Date(deadline), manual),
            _ => DesktopTexts.Format("Deadline_InDays", days, Date(deadline), manual),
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
