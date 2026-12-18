using System.Globalization;

namespace ContractTracker.Domain.Contracts;

/// <summary>
/// Berechnet den spätesten Zugangstag einer Kündigung gemäss PRD 10.1.
/// </summary>
/// <remarks>
/// Rechenweg: Die Kündigungsfrist ist der Zeitraum, der am Bezugsdatum endet. Die
/// Kündigung muss spätestens am Tag vor Beginn dieses Zeitraums zugehen. Beispiel:
/// 3 Monate zum 31.12. – Frist 01.10. bis 31.12., Zugang spätestens am 30.09.
/// Die Berechnung ist keine Rechtsauskunft; massgebend ist der Vertragstext.
/// </remarks>
public static class NoticeDeadlineCalculator
{
    private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("de-CH");

    public static NoticeDeadlineResult Calculate(Contract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);

        if (contract.Status is ContractStatus.Terminated or ContractStatus.Expired or ContractStatus.Archived)
        {
            return new NoticeDeadlineResult(
                NoticeDeadlineKind.NotApplicable,
                null,
                null,
                [],
                [$"Der Vertrag hat den Status „{StatusLabel(contract.Status)}\"; es wird keine Kündigungsfrist überwacht."],
                []);
        }

        var calculated = CalculateFromRules(contract);

        if (contract.ManualNoticeDeadline is { } manualDeadline)
        {
            var steps = new List<string>
            {
                $"Manuell gesetzter Termin: {Format(manualDeadline)}",
                $"Begründung: {contract.ManualNoticeReason}",
            };

            steps.Add(calculated.Deadline is { } calculatedDeadline
                ? $"Zum Vergleich berechnet: {Format(calculatedDeadline)}"
                : "Aus den erfassten Regeln lässt sich kein Vergleichstermin berechnen.");

            var hints = new List<string>(WeekendHints(manualDeadline));
            if (calculated.Deadline is { } other && other != manualDeadline)
            {
                hints.Add("Der manuelle Termin weicht vom berechneten Termin ab.");
            }

            return new NoticeDeadlineResult(
                NoticeDeadlineKind.Manual,
                manualDeadline,
                calculated.Deadline,
                steps,
                hints,
                []);
        }

        return calculated;
    }

    private static NoticeDeadlineResult CalculateFromRules(Contract contract)
    {
        var contradictions = new List<string>();
        if (contract.TermStart is { } start && contract.TermEnd is { } end && end < start)
        {
            contradictions.Add($"Laufzeitende {Format(end)} liegt vor dem Laufzeitbeginn {Format(start)}.");
        }

        if (contract.IsOpenEnded && contract.TermEnd.HasValue)
        {
            contradictions.Add("Der Vertrag ist als unbefristet markiert, hat aber ein Laufzeitende.");
        }

        if (contract.IsOpenEnded && contract.NoticeReference == NoticeReference.EndOfTerm)
        {
            contradictions.Add("Ein unbefristeter Vertrag hat kein Laufzeitende; als Bezug ein festes Datum erfassen.");
        }

        if (contradictions.Count > 0)
        {
            return new NoticeDeadlineResult(NoticeDeadlineKind.Contradictory, null, null, [], contradictions, []);
        }

        var missing = new List<string>();
        if (contract.NoticePeriod is null)
        {
            missing.Add("Kündigungsfrist");
        }

        DateOnly? referenceDate = null;
        string? referenceLabel = null;
        switch (contract.NoticeReference)
        {
            case null:
                missing.Add("Bezug der Kündigungsfrist");
                break;
            case NoticeReference.EndOfTerm when contract.TermEnd is null:
                missing.Add("Laufzeitende");
                break;
            case NoticeReference.EndOfTerm:
                referenceDate = contract.TermEnd;
                referenceLabel = "Laufzeitende";
                break;
            case NoticeReference.SpecificDate when contract.NoticeReferenceDate is null:
                missing.Add("Bezugsdatum");
                break;
            case NoticeReference.SpecificDate:
                referenceDate = contract.NoticeReferenceDate;
                referenceLabel = "Bezugsdatum";
                break;
        }

        if (missing.Count > 0 || referenceDate is null || contract.NoticePeriod is null)
        {
            return new NoticeDeadlineResult(
                NoticeDeadlineKind.Incomplete,
                null,
                null,
                [],
                ["Es fehlen Angaben; deshalb wird bewusst kein Termin berechnet."],
                missing);
        }

        var period = contract.NoticePeriod.Value;
        var periodStart = period.StartOfPeriodEndingOn(referenceDate.Value);
        var deadline = periodStart.AddDays(-1);

        var steps = new List<string>
        {
            $"{referenceLabel}: {Format(referenceDate.Value)}",
            $"Kündigungsfrist: {period}",
            $"Die Frist umfasst {Format(periodStart)} bis {Format(referenceDate.Value)}.",
            $"Die Kündigung muss spätestens am {Format(deadline)} zugehen.",
        };

        var hints = new List<string>(WeekendHints(deadline))
        {
            "Feiertage werden nicht geprüft. Die Berechnung ersetzt keine rechtliche Prüfung des Vertragstexts.",
        };

        return new NoticeDeadlineResult(NoticeDeadlineKind.Calculated, deadline, deadline, steps, hints, []);
    }

    private static IEnumerable<string> WeekendHints(DateOnly date)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            yield return $"Der Termin fällt auf einen {date.ToString("dddd", DisplayCulture)}. Er wird nicht automatisch verschoben.";
        }
    }

    internal static string Format(DateOnly date) =>
        date.ToString("ddd, dd.MM.yyyy", DisplayCulture);

    private static string StatusLabel(ContractStatus status) => status switch
    {
        ContractStatus.Draft => "Entwurf",
        ContractStatus.Active => "Aktiv",
        ContractStatus.Terminated => "Gekündigt",
        ContractStatus.Expired => "Ausgelaufen",
        ContractStatus.Archived => "Archiviert",
        _ => status.ToString(),
    };
}
