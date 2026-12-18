namespace ContractTracker.Domain.Contracts;

public sealed record RenewalProposal(DateOnly NextTermStart, DateOnly NextTermEnd);

/// <summary>
/// Schlägt die nächste Laufzeit gemäss PRD 10.2 vor. Der Vertrag wird nicht verändert;
/// die Übernahme bestätigt die Person.
/// </summary>
public static class RenewalCalculator
{
    public static RenewalProposal? Propose(Contract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);

        if (contract.RenewalType != RenewalType.Automatic
            || contract.RenewalPeriod is not { } period
            || contract.TermEnd is not { } termEnd
            || contract.IsOpenEnded)
        {
            return null;
        }

        var nextStart = termEnd.AddDays(1);
        return new RenewalProposal(nextStart, period.EndOfPeriodStartingOn(nextStart));
    }

    public static Contract Apply(Contract contract, RenewalProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(proposal);

        return contract with
        {
            TermStart = proposal.NextTermStart,
            TermEnd = proposal.NextTermEnd,
        };
    }
}
