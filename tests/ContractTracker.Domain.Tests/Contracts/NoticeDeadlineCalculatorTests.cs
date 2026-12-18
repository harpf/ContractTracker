using System.Globalization;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Domain.Tests.Contracts;

public sealed class NoticeDeadlineCalculatorTests
{
    private static Contract CompleteContract(
        DateOnly termEnd,
        Duration noticePeriod) => Contract.CreateNew("Erfundener Partner AG", "Erfundene Lizenz") with
    {
        Status = ContractStatus.Active,
        TermStart = new DateOnly(2026, 1, 1),
        TermEnd = termEnd,
        NoticePeriod = noticePeriod,
        NoticeReference = NoticeReference.EndOfTerm,
    };

    [Theory]
    // Jahresende, Monatsfrist
    [InlineData("2026-12-31", 3, TimeUnit.Months, "2026-09-30")]
    [InlineData("2026-12-31", 1, TimeUnit.Months, "2026-11-30")]
    // Monatsende mit unterschiedlich langen Monaten
    [InlineData("2026-09-30", 1, TimeUnit.Months, "2026-08-31")]
    [InlineData("2026-03-31", 1, TimeUnit.Months, "2026-02-28")]
    [InlineData("2028-03-31", 1, TimeUnit.Months, "2028-02-29")]
    // Schaltjahr: Ende Februar
    [InlineData("2028-02-29", 1, TimeUnit.Months, "2028-01-31")]
    [InlineData("2027-02-28", 1, TimeUnit.Months, "2027-01-31")]
    // Jahreswechsel
    [InlineData("2027-01-31", 2, TimeUnit.Months, "2026-11-30")]
    [InlineData("2027-01-15", 30, TimeUnit.Days, "2026-12-16")]
    // Tage, Wochen, Jahre
    [InlineData("2026-12-31", 14, TimeUnit.Days, "2026-12-17")]
    [InlineData("2026-12-31", 2, TimeUnit.Weeks, "2026-12-17")]
    [InlineData("2026-12-31", 1, TimeUnit.Years, "2025-12-31")]
    [InlineData("2029-02-28", 1, TimeUnit.Years, "2028-02-29")]
    public void Calculate_UsesCalendarUnits(
        string termEnd,
        int value,
        TimeUnit unit,
        string expectedDeadline)
    {
        var contract = CompleteContract(DateOnly.Parse(termEnd, CultureInfo.InvariantCulture), new Duration(value, unit));

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(NoticeDeadlineKind.Calculated, result.Kind);
        Assert.Equal(DateOnly.Parse(expectedDeadline, CultureInfo.InvariantCulture), result.Deadline);
    }

    [Fact]
    public void Calculate_ShowsReferencePeriodAndResultInSteps()
    {
        var contract = CompleteContract(new DateOnly(2026, 12, 31), new Duration(3, TimeUnit.Months));

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Contains(result.Steps, step => step.Contains("31.12.2026", StringComparison.Ordinal));
        Assert.Contains(result.Steps, step => step.Contains("3 Monate", StringComparison.Ordinal));
        Assert.Contains(result.Steps, step => step.Contains("01.10.2026", StringComparison.Ordinal));
        Assert.Contains(result.Steps, step => step.Contains("30.09.2026", StringComparison.Ordinal));
    }

    [Fact]
    public void Calculate_UsesSpecificReferenceDate()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundener Rahmenvertrag") with
        {
            IsOpenEnded = true,
            NoticePeriod = new Duration(6, TimeUnit.Months),
            NoticeReference = NoticeReference.SpecificDate,
            NoticeReferenceDate = new DateOnly(2027, 6, 30),
        };

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(NoticeDeadlineKind.Calculated, result.Kind);
        Assert.Equal(new DateOnly(2026, 12, 31), result.Deadline);
    }

    [Fact]
    public void Calculate_WithoutAnyRule_IsIncompleteAndNamesMissingFields()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundene Lizenz");

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(NoticeDeadlineKind.Incomplete, result.Kind);
        Assert.Null(result.Deadline);
        Assert.Contains("Kündigungsfrist", result.MissingFields);
        Assert.Contains("Bezug der Kündigungsfrist", result.MissingFields);
    }

    [Fact]
    public void Calculate_EndOfTermWithoutTermEnd_IsIncomplete()
    {
        var contract = CompleteContract(new DateOnly(2026, 12, 31), new Duration(3, TimeUnit.Months)) with
        {
            TermEnd = null,
        };

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(NoticeDeadlineKind.Incomplete, result.Kind);
        Assert.Equal(["Laufzeitende"], result.MissingFields);
        Assert.Null(result.Deadline);
    }

    [Fact]
    public void Calculate_OpenEndedWithoutReferenceDate_DoesNotInventTermEnd()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundener Wartungsvertrag") with
        {
            IsOpenEnded = true,
            NoticePeriod = new Duration(3, TimeUnit.Months),
        };

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(NoticeDeadlineKind.Incomplete, result.Kind);
        Assert.Null(result.Deadline);
    }

    [Fact]
    public void Calculate_TermEndBeforeStart_IsContradictory()
    {
        var contract = CompleteContract(new DateOnly(2025, 12, 31), new Duration(3, TimeUnit.Months)) with
        {
            TermStart = new DateOnly(2026, 1, 1),
        };

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(NoticeDeadlineKind.Contradictory, result.Kind);
        Assert.Null(result.Deadline);
    }

    [Fact]
    public void Calculate_OpenEndedWithTermEnd_IsContradictory()
    {
        var contract = CompleteContract(new DateOnly(2026, 12, 31), new Duration(3, TimeUnit.Months)) with
        {
            IsOpenEnded = true,
        };

        Assert.Equal(NoticeDeadlineKind.Contradictory, NoticeDeadlineCalculator.Calculate(contract).Kind);
    }

    [Theory]
    [InlineData(ContractStatus.Terminated)]
    [InlineData(ContractStatus.Expired)]
    [InlineData(ContractStatus.Archived)]
    public void Calculate_ForClosedContracts_IsNotApplicable(ContractStatus status)
    {
        var contract = CompleteContract(new DateOnly(2026, 12, 31), new Duration(3, TimeUnit.Months)) with
        {
            Status = status,
        };

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(NoticeDeadlineKind.NotApplicable, result.Kind);
        Assert.Null(result.Deadline);
    }

    [Fact]
    public void Calculate_WeekendDeadline_AddsHintButDoesNotShift()
    {
        // 3 Monate zum 31.01.2027: Frist 01.11.2026 bis 31.01.2027, Zugang bis Samstag, 31.10.2026.
        var contract = CompleteContract(new DateOnly(2027, 1, 31), new Duration(3, TimeUnit.Months));

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(new DateOnly(2026, 10, 31), result.Deadline);
        Assert.Equal(DayOfWeek.Saturday, result.Deadline!.Value.DayOfWeek);
        Assert.Contains(result.Hints, hint => hint.Contains("Samstag", StringComparison.Ordinal));
    }

    [Fact]
    public void Calculate_WeekdayDeadline_HasNoWeekendHint()
    {
        // 3 Monate zum 31.12.2026: Zugang bis Mittwoch, 30.09.2026.
        var contract = CompleteContract(new DateOnly(2026, 12, 31), new Duration(3, TimeUnit.Months));

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(DayOfWeek.Wednesday, result.Deadline!.Value.DayOfWeek);
        Assert.DoesNotContain(result.Hints, hint => hint.Contains("fällt auf", StringComparison.Ordinal));
    }

    [Fact]
    public void Calculate_ManualDeadline_OverridesAndKeepsCalculatedForComparison()
    {
        var contract = CompleteContract(new DateOnly(2026, 12, 31), new Duration(3, TimeUnit.Months)) with
        {
            ManualNoticeDeadline = new DateOnly(2026, 9, 15),
            ManualNoticeReason = "Erfundene Begründung: Sondervereinbarung",
        };

        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(NoticeDeadlineKind.Manual, result.Kind);
        Assert.Equal(new DateOnly(2026, 9, 15), result.Deadline);
        Assert.Equal(new DateOnly(2026, 9, 30), result.CalculatedDeadline);
        Assert.Contains(result.Steps, step => step.Contains("Sondervereinbarung", StringComparison.Ordinal));
        Assert.Contains(result.Hints, hint => hint.Contains("weicht", StringComparison.Ordinal));
    }

    [Fact]
    public void Result_ReportsOverdueAndDaysRemaining()
    {
        var contract = CompleteContract(new DateOnly(2026, 12, 31), new Duration(3, TimeUnit.Months));
        var result = NoticeDeadlineCalculator.Calculate(contract);

        Assert.Equal(10, result.DaysRemaining(new DateOnly(2026, 9, 20)));
        Assert.False(result.IsOverdue(new DateOnly(2026, 9, 30)));
        Assert.True(result.IsOverdue(new DateOnly(2026, 10, 1)));
    }
}
