using ContractTracker.Application.Contracts;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Tests.Contracts;

public sealed class ContractLifecycleTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    private static Contract With(ContractStatus status, DateOnly? termEnd) =>
        Contract.CreateNew("Erfundener Partner AG", "Erfundener Vertrag") with { Status = status, TermEnd = termEnd };

    [Theory]
    [InlineData(ContractStatus.Expired, null, true)]
    [InlineData(ContractStatus.Archived, "2030-01-01", true)]
    [InlineData(ContractStatus.Terminated, "2026-12-17", true)]
    [InlineData(ContractStatus.Terminated, "2026-12-18", false)]
    [InlineData(ContractStatus.Terminated, null, false)]
    [InlineData(ContractStatus.Active, "2020-12-31", false)]
    [InlineData(ContractStatus.Draft, null, false)]
    public void IsHistorical_FollowsStatusAndTermEnd(ContractStatus status, string? termEnd, bool expected)
    {
        var contract = With(status, termEnd is null ? null : DateOnly.Parse(termEnd, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(expected, ContractLifecycle.IsHistorical(contract, Today));
    }

    [Fact]
    public void Matches_SplitsCurrentAndHistoricalAndAllContainsBoth()
    {
        var current = With(ContractStatus.Active, new DateOnly(2027, 12, 31));
        var historical = With(ContractStatus.Expired, new DateOnly(2025, 12, 31));

        Assert.True(ContractLifecycle.Matches(current, ContractListFilter.Current, Today));
        Assert.False(ContractLifecycle.Matches(historical, ContractListFilter.Current, Today));
        Assert.True(ContractLifecycle.Matches(historical, ContractListFilter.Historical, Today));
        Assert.False(ContractLifecycle.Matches(current, ContractListFilter.Historical, Today));
        Assert.True(ContractLifecycle.Matches(current, ContractListFilter.All, Today));
        Assert.True(ContractLifecycle.Matches(historical, ContractListFilter.All, Today));
    }
}
