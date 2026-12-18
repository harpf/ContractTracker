using ContractTracker.Application.Calendar;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Tests.Calendar;

public sealed class DeadlineCalendarServiceTests
{
    [Fact]
    public void CreateNoticeDeadlineEvents_SkipsContractsWithoutDeadlineAndKeepsUidStable()
    {
        var complete = Contract.CreateNew("Erfundener Geheimpartner AG", "Erfundene Lizenz") with
        {
            Status = ContractStatus.Active,
            TermEnd = new DateOnly(2026, 12, 31),
            NoticePeriod = new Duration(3, TimeUnit.Months),
            NoticeReference = NoticeReference.EndOfTerm,
        };
        var incomplete = Contract.CreateNew("Erfundener Partner AG", "Ohne Frist");

        var first = DeadlineCalendarService.CreateNoticeDeadlineEvents([complete, incomplete]);
        var second = DeadlineCalendarService.CreateNoticeDeadlineEvents([complete with { Notes = "geändert" }]);

        var calendarEvent = Assert.Single(first);
        Assert.Equal(new DateOnly(2026, 9, 30), calendarEvent.Date);
        Assert.Equal(calendarEvent.Uid, Assert.Single(second).Uid);
        Assert.Contains("Erfundene Lizenz", calendarEvent.Summary, StringComparison.Ordinal);
        Assert.DoesNotContain("Geheimpartner", calendarEvent.Summary + calendarEvent.Description, StringComparison.Ordinal);
    }
}
