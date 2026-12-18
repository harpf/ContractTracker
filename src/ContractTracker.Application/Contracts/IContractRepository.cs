using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Contracts;

public interface IContractRepository
{
    Task<IReadOnlyList<Contract>> ListAsync(CancellationToken cancellationToken = default);

    Task<Contract?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Legt den Vertrag an oder aktualisiert ihn. Änderungen an fristrelevanten Feldern
    /// werden im Änderungsprotokoll festgehalten.
    /// </summary>
    /// <exception cref="ContractValidationException">Pflichtangaben fehlen.</exception>
    Task SaveAsync(Contract contract, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChangeLogEntry>> GetChangeLogAsync(Guid contractId, CancellationToken cancellationToken = default);
}

public sealed record ChangeLogEntry(
    DateTimeOffset TimestampUtc,
    string Action,
    string? Field,
    string? OldValue,
    string? NewValue,
    string ComputerName,
    string? Reason);
