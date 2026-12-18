using ContractTracker.Application.Contracts;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Tests.Contracts;

public sealed class ContractTimelineServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly Category Software = Category.Create(Guid.NewGuid(), "Erfundene Software", CategoryColor.Blue);
    private static readonly Category Facility = Category.Create(Guid.NewGuid(), "Erfundene Liegenschaft", CategoryColor.Amber);

    private static Contract Running(string title, DateOnly termEnd, params Category[] categories) =>
        Contract.CreateNew("Erfundener Partner AG", title) with
        {
            Status = ContractStatus.Active,
            TermStart = new DateOnly(2026, 1, 1),
            TermEnd = termEnd,
            NoticePeriod = new Duration(3, TimeUnit.Months),
            NoticeReference = NoticeReference.EndOfTerm,
            CategoryIds = categories.Select(category => category.Id).ToArray(),
        };

    [Fact]
    public void Create_GroupsByBadgeAndPutsContractsWithoutBadgeLast()
    {
        var contracts = new[]
        {
            Running("Ohne Badge", new DateOnly(2027, 1, 31)),
            Running("Lizenz", new DateOnly(2027, 12, 31), Software),
            Running("Miete", new DateOnly(2027, 3, 31), Facility),
        };

        var timeline = ContractTimelineService.Create(contracts, [Software, Facility], Today, 12);

        Assert.Equal(["Erfundene Liegenschaft", "Erfundene Software", ContractTimelineService.WithoutCategory],
            timeline.Groups.Select(group => group.Label));
        Assert.Null(timeline.Groups[^1].Category);
    }

    [Fact]
    public void Create_ContractWithTwoBadges_AppearsInBothGroups()
    {
        var contract = Running("Doppelt", new DateOnly(2027, 6, 30), Software, Facility);

        var timeline = ContractTimelineService.Create([contract], [Software, Facility], Today, 12);

        Assert.Equal(2, timeline.Groups.Count);
        Assert.All(timeline.Groups, group => Assert.Equal("Doppelt", Assert.Single(group.Entries).Contract.Title));
    }

    [Fact]
    public void Create_UnknownBadgeIds_FallBackToWithoutCategory()
    {
        var orphan = Category.Create(Guid.NewGuid(), "Gelöscht", CategoryColor.Rose);
        var contract = Running("Verwaist", new DateOnly(2027, 6, 30), orphan);

        var timeline = ContractTimelineService.Create([contract], [Software], Today, 12);

        Assert.Equal(ContractTimelineService.WithoutCategory, Assert.Single(timeline.Groups).Label);
    }

    [Fact]
    public void Create_ComputesRemainingTimeAndBarPositions()
    {
        var contract = Running("Lizenz", new DateOnly(2027, 12, 31), Software);

        var entry = ContractTimelineService.Create([contract], [Software], Today, 24).Groups[0].Entries[0];

        Assert.Equal(TimelineEntryState.Running, entry.State);
        Assert.Equal(378, entry.DaysRemaining);
        Assert.Equal(new CalendarSpan(12, 13), entry.Remaining);
        Assert.Equal(0d, entry.BarStart);
        Assert.InRange(entry.BarEnd, 0.5, 0.53);
        Assert.False(entry.ContinuesBeyondRange);
        Assert.NotNull(entry.NoticeMarker);
        Assert.True(entry.NoticeMarker < entry.BarEnd);
    }

    [Fact]
    public void Create_TermEndBeyondRange_IsClampedAndFlagged()
    {
        var contract = Running("Lang", new DateOnly(2030, 12, 31));

        var entry = ContractTimelineService.Create([contract], [], Today, 6).Groups[0].Entries[0];

        Assert.Equal(1d, entry.BarEnd);
        Assert.True(entry.ContinuesBeyondRange);
    }

    [Fact]
    public void Create_OpenEndedAndUnknownEnd_DoNotInventTermEnd()
    {
        var openEnded = Contract.CreateNew("Erfundener Partner AG", "Unbefristet") with { IsOpenEnded = true };
        var unknown = Contract.CreateNew("Erfundener Partner AG", "Ende offen");

        var entries = ContractTimelineService.Create([openEnded, unknown], [], Today, 12).Groups[0].Entries;

        var open = Assert.Single(entries, entry => entry.Contract.Title == "Unbefristet");
        Assert.Equal(TimelineEntryState.OpenEnded, open.State);
        Assert.Null(open.TermEnd);
        Assert.Null(open.DaysRemaining);

        var missing = Assert.Single(entries, entry => entry.Contract.Title == "Ende offen");
        Assert.Equal(TimelineEntryState.EndUnknown, missing.State);
        Assert.Null(missing.TermEnd);
        Assert.Equal(0d, missing.BarEnd);
    }

    [Fact]
    public void Create_ExcludesEndedExpiredAndArchived_ButKeepsTerminatedUntilTermEnd()
    {
        var contracts = new[]
        {
            Running("Vorbei", new DateOnly(2026, 12, 17)),
            Running("Ausgelaufen", new DateOnly(2027, 6, 30)) with { Status = ContractStatus.Expired },
            Running("Archiviert", new DateOnly(2027, 6, 30)) with { Status = ContractStatus.Archived },
            Running("Gekündigt", new DateOnly(2027, 6, 30)) with { Status = ContractStatus.Terminated },
            Running("Endet heute", Today),
        };

        var titles = ContractTimelineService.Create(contracts, [], Today, 12)
            .Groups.SelectMany(group => group.Entries).Select(entry => entry.Contract.Title);

        Assert.Equal(["Endet heute", "Gekündigt"], titles);
    }

    [Fact]
    public void Create_TicksAreMonthStartsWithinRange()
    {
        var timeline = ContractTimelineService.Create([], [], Today, 6);

        Assert.Equal(new DateOnly(2027, 1, 1), timeline.Ticks[0].Date);
        Assert.All(timeline.Ticks, tick => Assert.Equal(1, tick.Date.Day));
        Assert.All(timeline.Ticks, tick => Assert.InRange(tick.Position, 0d, 1d));
        Assert.Equal(6, timeline.Ticks.Count);
    }

    [Theory]
    [InlineData("2026-12-18", "2026-12-18", 0, 0)]
    [InlineData("2026-12-18", "2027-12-31", 12, 13)]
    // Monatsende bis Monatsende zählt als ganzer Monat, wie bei der Fristberechnung.
    [InlineData("2027-01-31", "2027-02-28", 1, 0)]
    [InlineData("2027-01-31", "2027-03-01", 1, 1)]
    [InlineData("2028-02-29", "2029-02-28", 12, 0)]
    [InlineData("2027-01-15", "2027-02-14", 0, 30)]
    public void CalendarSpan_Between_UsesCalendarMonths(string from, string to, int months, int days)
    {
        var span = CalendarSpan.Between(
            DateOnly.Parse(from, System.Globalization.CultureInfo.InvariantCulture),
            DateOnly.Parse(to, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(new CalendarSpan(months, days), span);
    }
}
