using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Contracts;

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Legt das Badge an oder ändert Name und Farbe.</summary>
    /// <exception cref="ContractValidationException">Der Name ist bereits vergeben.</exception>
    Task SaveAsync(Category category, CancellationToken cancellationToken = default);

    /// <summary>Löscht das Badge und entfernt es von allen Verträgen.</summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
