namespace ContractTracker.Domain.Contracts;

/// <summary>
/// Worauf sich die Kündigungsfrist bezieht.
/// </summary>
public enum NoticeReference
{
    /// <summary>Kündigung zum Laufzeitende.</summary>
    EndOfTerm,

    /// <summary>Kündigung zu einem ausdrücklich erfassten Datum.</summary>
    SpecificDate,
}
