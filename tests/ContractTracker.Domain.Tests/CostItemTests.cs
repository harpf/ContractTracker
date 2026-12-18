using ContractTracker.Domain.Costs;

namespace ContractTracker.Domain.Tests;

public sealed class CostItemTests
{
    [Fact]
    public void Create_PreservesDescriptionCurrencyAndTaxTreatment()
    {
        var item = CostItem.Create(
            "Erfundene Softwarelizenz",
            1234.50m,
            "chf",
            TaxTreatment.Gross,
            BillingInterval.Yearly);

        Assert.Equal("Erfundene Softwarelizenz", item.Description);
        Assert.Equal(1234.50m, item.Amount);
        Assert.Equal("CHF", item.CurrencyCode);
        Assert.Equal(TaxTreatment.Gross, item.TaxTreatment);
    }

    [Theory]
    [InlineData("", "Beschreibung")]
    [InlineData("Lizenz", "Betrag")]
    public void Create_RejectsInvalidRequiredValues(string description, string expectedMessagePart)
    {
        var amount = expectedMessagePart == "Betrag" ? -1m : 100m;

        var exception = Assert.Throws<ArgumentException>(() => CostItem.Create(
            description,
            amount,
            "CHF",
            TaxTreatment.Unspecified,
            BillingInterval.Monthly));

        Assert.Contains(expectedMessagePart, exception.Message);
    }

    [Theory]
    [InlineData("CH")]
    [InlineData("EURO")]
    [InlineData("12A")]
    public void Create_RejectsInvalidCurrencyCode(string currencyCode)
    {
        Assert.Throws<ArgumentException>(() => CostItem.Create(
            "Testposition",
            100m,
            currencyCode,
            TaxTreatment.Net,
            BillingInterval.Monthly));
    }

    [Theory]
    [InlineData(BillingInterval.Monthly, 1200, 1200, 14400)]
    [InlineData(BillingInterval.Quarterly, 1200, 400, 4800)]
    [InlineData(BillingInterval.HalfYearly, 1200, 200, 2400)]
    [InlineData(BillingInterval.Yearly, 1200, 100, 1200)]
    public void NormalizedCosts_UseBillingInterval(
        BillingInterval interval,
        decimal amount,
        decimal expectedMonthly,
        decimal expectedYearly)
    {
        var item = CostItem.Create(
            "Testposition",
            amount,
            "EUR",
            TaxTreatment.Unspecified,
            interval);

        Assert.Equal(expectedMonthly, item.MonthlyAmount);
        Assert.Equal(expectedYearly, item.YearlyAmount);
    }

    [Fact]
    public void EventBasedCosts_AreNotNormalized()
    {
        var item = CostItem.Create(
            "Testereignis",
            200m,
            "EUR",
            TaxTreatment.Net,
            BillingInterval.PerEvent);

        Assert.Null(item.MonthlyAmount);
        Assert.Null(item.YearlyAmount);
    }
}
