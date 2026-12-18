using ContractTracker.Domain.Costs;

namespace ContractTracker.Application.Costs;

public sealed record CostSummary(
    string CurrencyCode,
    TaxTreatment TaxTreatment,
    decimal MonthlyAmount,
    decimal YearlyAmount);

public static class CostSummaryService
{
    /// <summary>
    /// Fasst wiederkehrende Kosten je Währung und Steuerstatus zusammen. Einmalige und
    /// ereignisbezogene Positionen lassen sich nicht auf Monat oder Jahr umlegen und
    /// fliessen deshalb nicht ein.
    /// </summary>
    public static IReadOnlyList<CostSummary> CreateSummaries(
        IEnumerable<CostItem> items)
    {
        return items
            .Where(item => item.MonthlyAmount.HasValue && item.YearlyAmount.HasValue)
            .GroupBy(item => new { item.CurrencyCode, item.TaxTreatment })
            .Select(group => new CostSummary(
                group.Key.CurrencyCode,
                group.Key.TaxTreatment,
                group.Sum(item => item.MonthlyAmount!.Value),
                group.Sum(item => item.YearlyAmount!.Value)))
            .OrderBy(summary => summary.CurrencyCode, StringComparer.Ordinal)
            .ThenBy(summary => summary.TaxTreatment)
            .ToArray();
    }
}
