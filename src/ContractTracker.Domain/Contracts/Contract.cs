using ContractTracker.Domain.Costs;

namespace ContractTracker.Domain.Contracts;

/// <summary>
/// Vertrag gemäss PRD 9.2. Unbekannte Angaben bleiben leer; sie werden nie mit
/// plausiblen Werten gefüllt.
/// </summary>
public sealed record Contract
{
    public required Guid Id { get; init; }
    public required string PartnerName { get; init; }
    public required string Title { get; init; }
    public string? Subject { get; init; }
    public string? ContractNumber { get; init; }
    public ContractStatus Status { get; init; } = ContractStatus.Draft;

    public DateOnly? TermStart { get; init; }
    public DateOnly? TermEnd { get; init; }
    public bool IsOpenEnded { get; init; }

    public Duration? NoticePeriod { get; init; }
    public NoticeReference? NoticeReference { get; init; }
    public DateOnly? NoticeReferenceDate { get; init; }

    /// <summary>Leer heisst: noch nicht erfasst.</summary>
    public RenewalType? RenewalType { get; init; }
    public Duration? RenewalPeriod { get; init; }

    public DateOnly? ManualNoticeDeadline { get; init; }
    public string? ManualNoticeReason { get; init; }

    public string? Notes { get; init; }
    public IReadOnlyList<CostItem> CostItems { get; init; } = [];

    /// <summary>Zugeordnete Badges (<see cref="Category.Id"/>).</summary>
    public IReadOnlyList<Guid> CategoryIds { get; init; } = [];

    public static Contract CreateNew(string partnerName, string title) => new()
    {
        Id = Guid.NewGuid(),
        PartnerName = partnerName,
        Title = title,
    };

    /// <summary>
    /// Prüft Pflichtangaben und Regeln, die ein Speichern verhindern. Widersprüchliche
    /// Laufzeiten sind dagegen speicherbar und werden bei der Fristberechnung gemeldet.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(PartnerName))
        {
            errors.Add("Partner ist erforderlich.");
        }

        if (string.IsNullOrWhiteSpace(Title))
        {
            errors.Add("Bezeichnung ist erforderlich.");
        }

        if (ManualNoticeDeadline.HasValue && string.IsNullOrWhiteSpace(ManualNoticeReason))
        {
            errors.Add("Ein manueller Kündigungstermin braucht eine Begründung.");
        }

        if (NoticeReference == Contracts.NoticeReference.SpecificDate && !NoticeReferenceDate.HasValue)
        {
            errors.Add("Für den Bezug „festes Datum\" muss ein Datum erfasst sein.");
        }

        return errors;
    }
}
