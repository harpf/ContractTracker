namespace ContractTracker.Domain.Contracts;

public enum NoticeDeadlineKind
{
    /// <summary>Aus vollständigen Angaben berechnet.</summary>
    Calculated,

    /// <summary>Manuell gesetzter Termin mit Begründung.</summary>
    Manual,

    /// <summary>Es fehlen Angaben; es wird bewusst kein Termin angezeigt.</summary>
    Incomplete,

    /// <summary>Die Angaben widersprechen sich.</summary>
    Contradictory,

    /// <summary>Für diesen Vertrag ist keine Kündigung mehr nötig.</summary>
    NotApplicable,
}

/// <summary>
/// Ergebnis der Fristberechnung mit Rechenweg. <see cref="Deadline"/> ist der letzte
/// Tag, an dem die Kündigung beim Partner eingegangen sein muss.
/// </summary>
public sealed record NoticeDeadlineResult(
    NoticeDeadlineKind Kind,
    DateOnly? Deadline,
    DateOnly? CalculatedDeadline,
    IReadOnlyList<string> Steps,
    IReadOnlyList<string> Hints,
    IReadOnlyList<string> MissingFields)
{
    public bool HasDeadline => Deadline.HasValue;

    public int? DaysRemaining(DateOnly today) =>
        Deadline.HasValue ? Deadline.Value.DayNumber - today.DayNumber : null;

    public bool IsOverdue(DateOnly today) => Deadline.HasValue && Deadline.Value < today;
}
