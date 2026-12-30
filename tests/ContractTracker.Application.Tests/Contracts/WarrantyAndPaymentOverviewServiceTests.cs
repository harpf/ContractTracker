using ContractTracker.Application.Contracts;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Tests.Contracts;

public sealed class WarrantyAndPaymentOverviewServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    private static Contract With(string title, ContractStatus status = ContractStatus.Active) =>
        Contract.CreateNew("Erfundener Partner AG", title) with { Status = status };

    [Fact]
    public void Create_SortsWarrantiesByEndAndCountsOpenCases()
    {
        var contracts = new[]
        {
            With("Später") with { WarrantyEnd = new DateOnly(2028, 1, 1) },
            With("Abgelaufen") with { WarrantyEnd = new DateOnly(2026, 12, 1) },
            With("Mit Fällen") with
            {
                WarrantyEnd = new DateOnly(2027, 3, 31),
                WarrantyEntries =
                [
                    WarrantyEntry.Create(new DateOnly(2026, 10, 1), "Erfundener offener Fall"),
                    WarrantyEntry.Create(new DateOnly(2026, 9, 1), "Erfundener erledigter Fall") with { IsResolved = true },
                ],
            },
            With("Ohne Garantie"),
            With("Archiviert", ContractStatus.Archived) with { WarrantyEnd = new DateOnly(2027, 1, 1) },
        };

        var overview = WarrantyAndPaymentOverviewService.Create(contracts, Today);

        Assert.Equal(["Abgelaufen", "Mit Fällen", "Später"], overview.Warranties.Select(item => item.Contract.Title));
        Assert.True(overview.Warranties[0].IsExpired);
        Assert.Equal(-27, overview.Warranties[0].DaysRemaining);
        Assert.Equal(1, overview.Warranties[1].OpenEntries);
        Assert.Equal(1, overview.OpenWarrantyCases);
    }

    [Fact]
    public void Create_ListsCardsOfCurrentContractsByExpiry()
    {
        var contracts = new[]
        {
            With("Karte bald") with { Card = new PaymentCard("Erfundene Karte", null, "1111", 1, 2027) },
            With("Karte abgelaufen") with { Card = new PaymentCard("Erfundene Karte", null, "2222", 11, 2026) },
            With("Karte ohne Ablauf") with { Card = new PaymentCard("Erfundene Karte", null, "3333", null, null) },
            With("Historisch", ContractStatus.Expired) with { Card = new PaymentCard("Erfundene Karte", null, "4444", 6, 2027) },
        };

        var overview = WarrantyAndPaymentOverviewService.Create(contracts, Today);

        Assert.Equal(["Karte abgelaufen", "Karte bald"], overview.Cards.Select(item => item.Contract.Title));
        Assert.True(overview.Cards[0].IsExpired);
        Assert.Equal(new DateOnly(2027, 1, 31), overview.Cards[1].ValidUntil);
        Assert.Equal(34, overview.Cards[1].DaysRemaining);
    }
}
