namespace ContractTracker.Application.Contracts;

public sealed class ContractValidationException : Exception
{
    public ContractValidationException(IReadOnlyList<string> errors)
        : base(string.Join(" ", errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }
}
