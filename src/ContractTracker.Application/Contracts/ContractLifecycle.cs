using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Contracts;

public enum ContractListFilter
{
    Current,
    Historical,
    All,
}

public static class ContractLifecycle
{
    /// <summary>
    /// Historisch sind ausgelaufene und archivierte Verträge sowie gekündigte Verträge,
    /// deren Laufzeitende vorbei ist. Der Status wird nie automatisch geändert; ein aktiver
    /// Vertrag mit vergangenem Laufzeitende bleibt aktuell, damit er auffällt.
    /// </summary>
    public static bool IsHistorical(Contract contract, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(contract);

        return contract.Status is ContractStatus.Expired or ContractStatus.Archived
            || (contract.Status == ContractStatus.Terminated && contract.TermEnd is { } end && end < today);
    }

    public static bool Matches(Contract contract, ContractListFilter filter, DateOnly today) => filter switch
    {
        ContractListFilter.Current => !IsHistorical(contract, today),
        ContractListFilter.Historical => IsHistorical(contract, today),
        _ => true,
    };
}
