using ContractTracker.Domain.Localization;

namespace ContractTracker.Domain.Contracts;

/// <summary>Eintrag im Garantieverlauf, z. B. eine Reklamation oder Reparatur.</summary>
public sealed record WarrantyEntry(Guid Id, DateOnly Date, string Description, bool IsResolved)
{
    public static WarrantyEntry Create(DateOnly date, string description)
    {
        var text = description?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            throw new ArgumentException(DomainTexts.Get("Warranty.Error.DescriptionRequired"), nameof(description));
        }

        return new WarrantyEntry(Guid.NewGuid(), date, text, IsResolved: false);
    }
}
