using ContractTracker.Domain.Localization;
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
                [DomainTexts.Format("Notice.NotApplicable", StatusLabel(contract.Status))],
                []);
        }

        var calculated = CalculateFromRules(contract);

        if (contract.ManualNoticeDeadline is { } manualDeadline)
        {
            var steps = new List<string>
            {
                DomainTexts.Format("Notice.Manual.Date", Format(manualDeadline)),
                DomainTexts.Format("Notice.Manual.Reason", contract.ManualNoticeReason),
            };

            steps.Add(calculated.Deadline is { } calculatedDeadline
                ? DomainTexts.Format("Notice.Manual.Compared", Format(calculatedDeadline))
                : DomainTexts.Get("Notice.Manual.NoComparison"));

            var hints = new List<string>(WeekendHints(manualDeadline));
            if (calculated.Deadline is { } other && other != manualDeadline)
            {
                hints.Add(DomainTexts.Get("Notice.Manual.Differs"));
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
            contradictions.Add(DomainTexts.Format("Notice.Contradiction.EndBeforeStart", Format(end), Format(start)));
        }

        if (contract.IsOpenEnded && contract.TermEnd.HasValue)
        {
            contradictions.Add(DomainTexts.Get("Notice.Contradiction.OpenEndedWithEnd"));
        }

        if (contract.IsOpenEnded && contract.NoticeReference == NoticeReference.EndOfTerm)
        {
            contradictions.Add(DomainTexts.Get("Notice.Contradiction.OpenEndedEndOfTerm"));
        }

        if (contradictions.Count > 0)
        {
            return new NoticeDeadlineResult(NoticeDeadlineKind.Contradictory, null, null, [], contradictions, []);
        }

        var missing = new List<string>();
        if (contract.NoticePeriod is null)
        {
            missing.Add(DomainTexts.Get("Notice.Field.NoticePeriod"));
        }

        DateOnly? referenceDate = null;
        var referenceStepKey = string.Empty;
        switch (contract.NoticeReference)
        {
            case null:
                missing.Add(DomainTexts.Get("Notice.Field.Reference"));
                break;
            case NoticeReference.EndOfTerm when contract.TermEnd is null:
                missing.Add(DomainTexts.Get("Notice.Field.TermEnd"));
                break;
            case NoticeReference.EndOfTerm:
                referenceDate = contract.TermEnd;
                referenceStepKey = "Notice.Step.TermEnd";
                break;
            case NoticeReference.SpecificDate when contract.NoticeReferenceDate is null:
                missing.Add(DomainTexts.Get("Notice.Field.ReferenceDate"));
                break;
            case NoticeReference.SpecificDate:
                referenceDate = contract.NoticeReferenceDate;
                referenceStepKey = "Notice.Step.ReferenceDate";
                break;
        }

        if (missing.Count > 0 || referenceDate is null || contract.NoticePeriod is null)
        {
            return new NoticeDeadlineResult(
                NoticeDeadlineKind.Incomplete,
                null,
                null,
                [],
                [DomainTexts.Get("Notice.Incomplete")],
                missing);
        }

        var period = contract.NoticePeriod.Value;
        var periodStart = period.StartOfPeriodEndingOn(referenceDate.Value);
        var deadline = periodStart.AddDays(-1);

        var steps = new List<string>
        {
            DomainTexts.Format(referenceStepKey, Format(referenceDate.Value)),
            DomainTexts.Format("Notice.Step.Period", period),
            DomainTexts.Format("Notice.Step.Covers", Format(periodStart), Format(referenceDate.Value)),
            DomainTexts.Format("Notice.Step.Deadline", Format(deadline)),
        };

        var hints = new List<string>(WeekendHints(deadline))
        {
            DomainTexts.Get("Notice.Hint.Holidays"),
        };

        return new NoticeDeadlineResult(NoticeDeadlineKind.Calculated, deadline, deadline, steps, hints, []);
    }

    private static IEnumerable<string> WeekendHints(DateOnly date)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            yield return DomainTexts.Format("Notice.Hint.Weekend", date.ToString("dddd", TextCulture.Current));
        }
    }

    internal static string Format(DateOnly date) => TextCulture.FormatDate(date);

    private static string StatusLabel(ContractStatus status) => status switch
    {
        ContractStatus.Draft => DomainTexts.Get("Status.Draft"),
        ContractStatus.Active => DomainTexts.Get("Status.Active"),
        ContractStatus.Terminated => DomainTexts.Get("Status.Terminated"),
        ContractStatus.Expired => DomainTexts.Get("Status.Expired"),
        ContractStatus.Archived => DomainTexts.Get("Status.Archived"),
        _ => status.ToString(),
    };
}
