using ContractTracker.Application.Contracts;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Tests.Contracts;

public sealed class DeadlineOverviewServiceTests
{
    private static Contract WithTermEnd(string title, DateOnly termEnd) =>
        Contract.CreateNew("Erfundener Partner AG", title) with
        {
            Status = ContractStatus.Active,
            TermEnd = termEnd,
            NoticePeriod = new Duration(1, TimeUnit.Months),
            NoticeReference = NoticeReference.EndOfTerm,
        };

    [Fact]
    public void Create_SortsByDeadlineAndPutsIncompleteLast()
    {
        var today = new DateOnly(2026, 12, 8);
        var contracts = new[]
        {
            Contract.CreateNew("Erfundener Partner AG", "Unvollständig"),
            WithTermEnd("Später", new DateOnly(2027, 6, 30)),
            WithTermEnd("Überfällig", new DateOnly(2026, 12, 31)),
            WithTermEnd("Bald", new DateOnly(2027, 1, 31)),
        };

        var items = DeadlineOverviewService.Create(contracts, today);

        Assert.Equal(["Überfällig", "Bald", "Später", "Unvollständig"], items.Select(item => item.Contract.Title));
        Assert.True(items[0].IsOverdue);
        Assert.Equal(-8, items[0].DaysRemaining);
        Assert.Equal(23, items[1].DaysRemaining);
        Assert.Null(items[3].DaysRemaining);
    }
}
