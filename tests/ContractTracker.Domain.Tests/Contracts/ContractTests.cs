using ContractTracker.Domain.Contracts;

namespace ContractTracker.Domain.Tests.Contracts;

public sealed class ContractTests
{
    [Fact]
    public void Validate_RequiresPartnerAndTitle()
    {
        var contract = Contract.CreateNew(" ", "");

        var errors = contract.Validate();

        Assert.Contains(errors, error => error.Contains("Partner", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("Bezeichnung", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_ManualDeadlineRequiresReason()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundene Lizenz") with
        {
            ManualNoticeDeadline = new DateOnly(2026, 9, 30),
        };

        Assert.Contains(contract.Validate(), error => error.Contains("Begründung", StringComparison.Ordinal));
        Assert.Empty((contract with { ManualNoticeReason = "Erfundene Begründung" }).Validate());
    }

    [Fact]
    public void Validate_SpecificReferenceRequiresDate()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundene Lizenz") with
        {
            NoticeReference = NoticeReference.SpecificDate,
        };

        Assert.NotEmpty(contract.Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Duration_RejectsNonPositiveValues(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Duration(value, TimeUnit.Months));
    }

    [Theory]
    [InlineData(1, TimeUnit.Months, "1 Monat")]
    [InlineData(3, TimeUnit.Months, "3 Monate")]
    [InlineData(1, TimeUnit.Years, "1 Jahr")]
    [InlineData(14, TimeUnit.Days, "14 Tage")]
    [InlineData(2, TimeUnit.Weeks, "2 Wochen")]
    public void Duration_HasGermanLabel(int value, TimeUnit unit, string expected)
    {
        Assert.Equal(expected, new Duration(value, unit).ToString());
    }
}
