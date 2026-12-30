using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Contracts;

public sealed record WarrantyOverviewItem(
    Contract Contract,
    DateOnly WarrantyEnd,
    int DaysRemaining,
    int OpenEntries)
{
    public bool IsExpired => DaysRemaining < 0;
}

public sealed record CardOverviewItem(
    Contract Contract,
    PaymentCard Card,
    DateOnly ValidUntil,
    int DaysRemaining)
{
    public bool IsExpired => DaysRemaining < 0;
}

public sealed record WarrantyAndPaymentOverview(
    IReadOnlyList<WarrantyOverviewItem> Warranties,
    IReadOnlyList<CardOverviewItem> Cards,
    int OpenWarrantyCases);

public static class WarrantyAndPaymentOverviewService
{
    /// <summary>
    /// Garantien nach Ende sortiert (abgelaufene zuerst) und Karten nach Ablauf. Archivierte
    /// Verträge fehlen; Karten nur bei aktuellen Verträgen, weil nur dort noch abgebucht wird.
    /// </summary>
    public static WarrantyAndPaymentOverview Create(IEnumerable<Contract> contracts, DateOnly today)
    {
        var relevant = contracts.Where(contract => contract.Status != ContractStatus.Archived).ToArray();

        var warranties = relevant
            .Where(contract => contract.WarrantyEnd.HasValue)
            .Select(contract => new WarrantyOverviewItem(
                contract,
                contract.WarrantyEnd!.Value,
                contract.WarrantyEnd.Value.DayNumber - today.DayNumber,
                contract.WarrantyEntries.Count(entry => !entry.IsResolved)))
            .OrderBy(item => item.WarrantyEnd)
            .ThenBy(item => item.Contract.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        var cards = relevant
            .Where(contract => !ContractLifecycle.IsHistorical(contract, today) && contract.Card?.ValidUntil is not null)
            .Select(contract => new CardOverviewItem(
                contract,
                contract.Card!,
                contract.Card!.ValidUntil!.Value,
                contract.Card.ValidUntil.Value.DayNumber - today.DayNumber))
            .OrderBy(item => item.ValidUntil)
            .ThenBy(item => item.Contract.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        var openCases = relevant.Sum(contract => contract.WarrantyEntries.Count(entry => !entry.IsResolved));
        return new WarrantyAndPaymentOverview(warranties, cards, openCases);
    }
}
