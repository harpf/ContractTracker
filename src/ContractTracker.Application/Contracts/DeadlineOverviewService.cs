using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Contracts;

public sealed record DeadlineOverviewItem(
    Contract Contract,
    NoticeDeadlineResult Result,
    bool IsOverdue,
    int? DaysRemaining);

public static class DeadlineOverviewService
{
    /// <summary>
    /// Berechnet die Fristen aller Verträge und sortiert nach Dringlichkeit: Termine
    /// aufsteigend (überfällige zuerst), danach Verträge ohne Termin.
    /// </summary>
    public static IReadOnlyList<DeadlineOverviewItem> Create(
        IEnumerable<Contract> contracts,
        DateOnly today)
    {
        return contracts
            .Select(contract =>
            {
                var result = NoticeDeadlineCalculator.Calculate(contract);
                return new DeadlineOverviewItem(
                    contract,
                    result,
                    result.IsOverdue(today),
                    result.DaysRemaining(today));
            })
            .OrderBy(item => item.Result.Deadline.HasValue ? 0 : 1)
            .ThenBy(item => item.Result.Deadline)
            .ThenBy(item => item.Contract.PartnerName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.Contract.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }
}
