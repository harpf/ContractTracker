using ContractTracker.Application.Costs;
using ContractTracker.Domain.Costs;

namespace ContractTracker.Application.Tests;

public sealed class CostSummaryServiceTests
{
    [Fact]
    public void CreateSummaries_SeparatesCurrencyAndTaxTreatment()
    {
        var items = new[]
        {
            CostItem.Create("A", 120m, "CHF", TaxTreatment.Gross, BillingInterval.Monthly),
            CostItem.Create("B", 80m, "CHF", TaxTreatment.Net, BillingInterval.Monthly),
            CostItem.Create("C", 50m, "EUR", TaxTreatment.Gross, BillingInterval.Monthly),
        };

        var summaries = CostSummaryService.CreateSummaries(items);

        Assert.Collection(
            summaries,
            summary =>
            {
                Assert.Equal("CHF", summary.CurrencyCode);
                Assert.Equal(TaxTreatment.Gross, summary.TaxTreatment);
                Assert.Equal(120m, summary.MonthlyAmount);
            },
            summary =>
            {
                Assert.Equal("CHF", summary.CurrencyCode);
                Assert.Equal(TaxTreatment.Net, summary.TaxTreatment);
                Assert.Equal(80m, summary.MonthlyAmount);
            },
            summary =>
            {
                Assert.Equal("EUR", summary.CurrencyCode);
                Assert.Equal(TaxTreatment.Gross, summary.TaxTreatment);
                Assert.Equal(50m, summary.MonthlyAmount);
            });
    }

    [Fact]
    public void CreateSummaries_ContainsMonthlyAndYearlyTotals()
    {
        var items = new[]
        {
            CostItem.Create("Jahr", 1200m, "CHF", TaxTreatment.Net, BillingInterval.Yearly),
            CostItem.Create("Monat", 10m, "CHF", TaxTreatment.Net, BillingInterval.Monthly),
        };

        var summary = Assert.Single(CostSummaryService.CreateSummaries(items));

        Assert.Equal(110m, summary.MonthlyAmount);
        Assert.Equal(1320m, summary.YearlyAmount);
    }

    [Theory]
    [InlineData(BillingInterval.OneTime)]
    [InlineData(BillingInterval.PerEvent)]
    public void CreateSummaries_IgnoresNonRecurringItems(BillingInterval interval)
    {
        var items = new[]
        {
            CostItem.Create("Nicht wiederkehrend", 500m, "EUR", TaxTreatment.Net, interval),
        };

        Assert.Empty(CostSummaryService.CreateSummaries(items));
    }
}
