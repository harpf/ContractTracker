using ContractTracker.Domain.Contracts;

namespace ContractTracker.Domain.Tests.Contracts;

public sealed class PaymentAndWarrantyTests
{
    // 4111 1111 1111 1111 ist die öffentlich bekannte Visa-Testnummer, kein echtes Konto.
    [Theory]
    [InlineData("Karte 4111 1111 1111 1111 hinterlegt", true)]
    [InlineData("4111-1111-1111-1111", true)]
    [InlineData("4111111111111111", true)]
    [InlineData("Vertragsnummer 2026-000123", false)]
    [InlineData("Kundennummer 1234567890123456", false)]
    [InlineData("Endet auf 1111", false)]
    [InlineData(null, false)]
    public void CardNumberGuard_DetectsOnlyLuhnValidCardNumbers(string? text, bool expected)
    {
        Assert.Equal(expected, CardNumberGuard.ContainsCardNumber(text));
    }

    [Fact]
    public void PaymentCard_ValidUntil_IsLastDayOfExpiryMonth()
    {
        Assert.Equal(new DateOnly(2028, 2, 29), new PaymentCard("Visa", null, "1234", 2, 2028).ValidUntil);
        Assert.Equal(new DateOnly(2027, 11, 30), new PaymentCard(null, null, null, 11, 2027).ValidUntil);
        Assert.Null(new PaymentCard("Visa", null, "1234", null, null).ValidUntil);
    }

    [Theory]
    [InlineData("12345", 1, 2027)]
    [InlineData("12a4", 1, 2027)]
    [InlineData("1234", 13, 2027)]
    [InlineData("1234", 0, 2027)]
    [InlineData("1234", 5, null)]
    public void PaymentCard_RejectsInvalidValues(string last4, int? month, int? year)
    {
        Assert.NotEmpty(new PaymentCard("Visa", "Erfundene Person", last4, month, year).Validate());
    }

    [Fact]
    public void PaymentCard_DisplayShowsOnlyLastFourDigits()
    {
        var card = new PaymentCard("Visa", "Erfundene Person", "4242", 3, 2027);

        Assert.Equal("Visa · •••• 4242 · gültig bis 03/2027", card.Display);
        Assert.Empty(card.Validate());
    }

    [Fact]
    public void Contract_WithFullCardNumberInNotes_IsRejected()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundenes Abo") with
        {
            PaymentMethod = PaymentMethod.CreditCard,
            Notes = "Bezahlt mit 4111 1111 1111 1111",
        };

        Assert.Contains(contract.Validate(), error => error.Contains("Kartennummer", StringComparison.Ordinal));
    }

    [Fact]
    public void Contract_WarrantyEndBeforeStart_IsRejected()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundenes Gerät") with
        {
            WarrantyStart = new DateOnly(2026, 6, 1),
            WarrantyEnd = new DateOnly(2026, 5, 31),
        };

        Assert.Contains(contract.Validate(), error => error.Contains("Garantieende", StringComparison.Ordinal));
    }

    [Fact]
    public void WarrantyEntry_RequiresDescription()
    {
        Assert.Throws<ArgumentException>(() => WarrantyEntry.Create(new DateOnly(2026, 12, 1), "  "));
        var entry = WarrantyEntry.Create(new DateOnly(2026, 12, 1), " Erfundene Reklamation ");
        Assert.Equal("Erfundene Reklamation", entry.Description);
        Assert.False(entry.IsResolved);
    }
}
