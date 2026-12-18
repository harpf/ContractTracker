using System.Globalization;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Domain.Tests.Contracts;

public sealed class RenewalCalculatorTests
{
    private static Contract AutomaticRenewal(DateOnly termEnd, Duration period) =>
        Contract.CreateNew("Erfundener Partner AG", "Erfundene Jahreslizenz") with
        {
            TermStart = new DateOnly(2026, 1, 1),
            TermEnd = termEnd,
            RenewalType = RenewalType.Automatic,
            RenewalPeriod = period,
        };

    [Theory]
    [InlineData("2026-12-31", 1, TimeUnit.Years, "2027-01-01", "2027-12-31")]
    [InlineData("2026-06-30", 6, TimeUnit.Months, "2026-07-01", "2026-12-31")]
    [InlineData("2028-02-29", 1, TimeUnit.Months, "2028-03-01", "2028-03-31")]
    [InlineData("2027-01-31", 1, TimeUnit.Months, "2027-02-01", "2027-02-28")]
    public void Propose_ContinuesAfterTermEnd(
        string termEnd,
        int value,
        TimeUnit unit,
        string expectedStart,
        string expectedEnd)
    {
        var proposal = RenewalCalculator.Propose(AutomaticRenewal(DateOnly.Parse(termEnd, CultureInfo.InvariantCulture), new Duration(value, unit)));

        Assert.NotNull(proposal);
        Assert.Equal(DateOnly.Parse(expectedStart, CultureInfo.InvariantCulture), proposal.NextTermStart);
        Assert.Equal(DateOnly.Parse(expectedEnd, CultureInfo.InvariantCulture), proposal.NextTermEnd);
    }

    [Fact]
    public void Propose_WithoutRequiredData_ReturnsNull()
    {
        var contract = AutomaticRenewal(new DateOnly(2026, 12, 31), new Duration(1, TimeUnit.Years));

        Assert.Null(RenewalCalculator.Propose(contract with { RenewalPeriod = null }));
        Assert.Null(RenewalCalculator.Propose(contract with { TermEnd = null }));
        Assert.Null(RenewalCalculator.Propose(contract with { RenewalType = RenewalType.ConfirmationRequired }));
        Assert.Null(RenewalCalculator.Propose(contract with { RenewalType = null }));
    }

    [Fact]
    public void Propose_DoesNotChangeContract_ApplyReturnsNewTerm()
    {
        var contract = AutomaticRenewal(new DateOnly(2026, 12, 31), new Duration(1, TimeUnit.Years));

        var proposal = RenewalCalculator.Propose(contract)!;
        var renewed = RenewalCalculator.Apply(contract, proposal);

        Assert.Equal(new DateOnly(2026, 12, 31), contract.TermEnd);
        Assert.Equal(new DateOnly(2027, 1, 1), renewed.TermStart);
        Assert.Equal(new DateOnly(2027, 12, 31), renewed.TermEnd);
    }
}
