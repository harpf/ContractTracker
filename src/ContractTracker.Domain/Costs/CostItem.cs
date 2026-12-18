namespace ContractTracker.Domain.Costs;

public sealed record CostItem
{
    private CostItem(
        string description,
        decimal amount,
        string currencyCode,
        TaxTreatment taxTreatment,
        BillingInterval billingInterval)
    {
        Description = description;
        Amount = amount;
        CurrencyCode = currencyCode;
        TaxTreatment = taxTreatment;
        BillingInterval = billingInterval;
    }

    public string Description { get; }
    public decimal Amount { get; }
    public string CurrencyCode { get; }
    public TaxTreatment TaxTreatment { get; }
    public BillingInterval BillingInterval { get; }

    public decimal? MonthlyAmount => BillingInterval switch
    {
        BillingInterval.Monthly => Amount,
        BillingInterval.Quarterly => Amount / 3m,
        BillingInterval.HalfYearly => Amount / 6m,
        BillingInterval.Yearly => Amount / 12m,
        _ => null,
    };

    public decimal? YearlyAmount => BillingInterval switch
    {
        BillingInterval.Monthly => Amount * 12m,
        BillingInterval.Quarterly => Amount * 4m,
        BillingInterval.HalfYearly => Amount * 2m,
        BillingInterval.Yearly => Amount,
        _ => null,
    };

    public static CostItem Create(
        string description,
        decimal amount,
        string currencyCode,
        TaxTreatment taxTreatment,
        BillingInterval billingInterval)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Beschreibung ist erforderlich.", nameof(description));
        }

        if (amount < 0)
        {
            throw new ArgumentException("Betrag darf nicht negativ sein.", nameof(amount));
        }

        return new CostItem(
            description.Trim(),
            amount,
            NormalizeCurrencyCode(currencyCode),
            taxTreatment,
            billingInterval);
    }

    private static string NormalizeCurrencyCode(string currencyCode)
    {
        var normalized = currencyCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalized.Length != 3 || normalized.Any(character => character is < 'A' or > 'Z'))
        {
            throw new ArgumentException("Währung muss ein ISO-4217-Code mit drei Buchstaben sein.", nameof(currencyCode));
        }

        return normalized;
    }
}
