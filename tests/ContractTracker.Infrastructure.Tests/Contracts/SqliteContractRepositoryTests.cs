using ContractTracker.Application.Contracts;
using ContractTracker.Application.Workspaces;
using ContractTracker.Domain.Contracts;
using ContractTracker.Domain.Costs;
using ContractTracker.Infrastructure.Workspaces;

namespace ContractTracker.Infrastructure.Tests.Contracts;

public sealed class SqliteContractRepositoryTests : IAsyncLifetime
{
    private const string Password = "correct horse battery staple";

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "ContractTracker.Tests",
        Guid.NewGuid().ToString("N"));

    private readonly SqlCipherWorkspaceDatabase _database = new(TimeProvider.System, "ERFUNDENER-RECHNER");
    private IWorkspaceSession _session = null!;

    public async Task InitializeAsync()
    {
        _session = await _database.CreateAsync(_directory, Password);
    }

    public async Task DisposeAsync()
    {
        await _session.DisposeAsync();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static Contract FullContract() => Contract.CreateNew("Erfundener Partner AG", "Erfundene Jahreslizenz") with
    {
        Subject = "Erfundener Gegenstand",
        ContractNumber = "ERF-0001",
        Status = ContractStatus.Active,
        TermStart = new DateOnly(2026, 1, 1),
        TermEnd = new DateOnly(2026, 12, 31),
        NoticePeriod = new Duration(3, TimeUnit.Months),
        NoticeReference = NoticeReference.EndOfTerm,
        RenewalType = RenewalType.Automatic,
        RenewalPeriod = new Duration(1, TimeUnit.Years),
        Notes = "Erfundene Notiz",
        CostItems =
        [
            CostItem.Create("Erfundene Lizenz", 1234.56m, "EUR", TaxTreatment.Net, BillingInterval.Yearly),
            CostItem.Create("Erfundene Pauschale", 99.90m, "CHF", TaxTreatment.Unspecified, BillingInterval.PerEvent),
        ],
    };

    [Fact]
    public async Task SaveAndGet_RoundTripsAllFields()
    {
        var contract = FullContract();

        await _session.Contracts.SaveAsync(contract);
        var loaded = await _session.Contracts.GetAsync(contract.Id);

        Assert.NotNull(loaded);
        Assert.Equal(contract with { CostItems = [] }, loaded with { CostItems = [] });
        Assert.Equal(contract.CostItems, loaded.CostItems);
    }

    [Fact]
    public async Task SaveAndGet_RoundTripsWarrantyAndPayment()
    {
        var entry = WarrantyEntry.Create(new DateOnly(2026, 11, 3), "Erfundene Reklamation: Gerät startet nicht");
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundenes Gerät") with
        {
            WarrantyStart = new DateOnly(2025, 1, 15),
            WarrantyEnd = new DateOnly(2027, 1, 14),
            WarrantyEntries = [entry, WarrantyEntry.Create(new DateOnly(2026, 12, 1), "Erfundene Reparatur") with { IsResolved = true }],
            PaymentMethod = PaymentMethod.CreditCard,
            PaymentNote = "Erfundene Notiz zur Zahlung",
            Card = new PaymentCard("Erfundene Karte", "Erfundene Person", "4242", 8, 2028),
        };

        await _session.Contracts.SaveAsync(contract);
        var loaded = await _session.Contracts.GetAsync(contract.Id);

        Assert.NotNull(loaded);
        Assert.Equal(contract.WarrantyStart, loaded.WarrantyStart);
        Assert.Equal(contract.WarrantyEnd, loaded.WarrantyEnd);
        Assert.Equal(contract.WarrantyEntries, loaded.WarrantyEntries);
        Assert.Equal(PaymentMethod.CreditCard, loaded.PaymentMethod);
        Assert.Equal("Erfundene Notiz zur Zahlung", loaded.PaymentNote);
        Assert.Equal(contract.Card, loaded.Card);
    }

    [Fact]
    public async Task Save_WithoutCard_LoadsNullCard()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundene Rechnung") with { PaymentMethod = PaymentMethod.Invoice };

        await _session.Contracts.SaveAsync(contract);

        Assert.Null((await _session.Contracts.GetAsync(contract.Id))!.Card);
    }

    [Fact]
    public async Task Save_FullCardNumber_IsRejectedAndNothingStored()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundenes Abo") with
        {
            PaymentNote = "Karte 4111 1111 1111 1111",
        };

        await Assert.ThrowsAsync<ContractValidationException>(() => _session.Contracts.SaveAsync(contract));
        Assert.Empty(await _session.Contracts.ListAsync());
    }

    [Fact]
    public async Task Update_LogsPaymentChangesWithMaskedCard()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundenes Abo");
        await _session.Contracts.SaveAsync(contract);

        await _session.Contracts.SaveAsync(contract with
        {
            PaymentMethod = PaymentMethod.CreditCard,
            Card = new PaymentCard("Erfundene Karte", null, "4242", 8, 2028),
        });

        var log = await _session.Contracts.GetChangeLogAsync(contract.Id);
        Assert.Contains(log, entry => entry.Field == "Zahlungsart" && entry.NewValue == "CreditCard");
        var card = Assert.Single(log, entry => entry.Field == "Karte");
        Assert.Equal("Erfundene Karte · •••• 4242 · gültig bis 08/2028", card.NewValue);
    }

    [Fact]
    public async Task Save_UnknownOptionalValues_StayEmpty()
    {
        var contract = Contract.CreateNew("Erfundener Partner AG", "Erfundener Entwurf");

        await _session.Contracts.SaveAsync(contract);
        var loaded = await _session.Contracts.GetAsync(contract.Id);

        Assert.NotNull(loaded);
        Assert.Null(loaded.TermEnd);
        Assert.Null(loaded.NoticePeriod);
        Assert.Null(loaded.RenewalType);
        Assert.Equal(NoticeDeadlineKind.Incomplete, NoticeDeadlineCalculator.Calculate(loaded).Kind);
    }

    [Fact]
    public async Task Save_PersistsAcrossSessions()
    {
        var contract = FullContract();
        await _session.Contracts.SaveAsync(contract);
        await _session.DisposeAsync();

        _session = await _database.OpenAsync(_directory, Password);

        var loaded = Assert.Single(await _session.Contracts.ListAsync());
        Assert.Equal(contract.Id, loaded.Id);
        Assert.Equal(new DateOnly(2026, 9, 30), NoticeDeadlineCalculator.Calculate(loaded).Deadline);
    }

    [Fact]
    public async Task Save_InvalidContract_IsRejected()
    {
        var contract = FullContract() with { ManualNoticeDeadline = new DateOnly(2026, 9, 1) };

        var exception = await Assert.ThrowsAsync<ContractValidationException>(() =>
            _session.Contracts.SaveAsync(contract));

        Assert.Contains(exception.Errors, error => error.Contains("Begründung", StringComparison.Ordinal));
        Assert.Empty(await _session.Contracts.ListAsync());
    }

    [Fact]
    public async Task Save_SamePartnerNameIgnoringCase_ReusesPartner()
    {
        await _session.Contracts.SaveAsync(Contract.CreateNew("Erfundener Partner AG", "Vertrag A"));
        await _session.Contracts.SaveAsync(Contract.CreateNew("erfundener partner ag", "Vertrag B"));

        var contracts = await _session.Contracts.ListAsync();

        Assert.Equal(2, contracts.Count);
        Assert.All(contracts, contract => Assert.Equal("Erfundener Partner AG", contract.PartnerName));
    }

    [Fact]
    public async Task Update_LogsDeadlineRelevantChangesWithComputerAndReason()
    {
        var contract = FullContract();
        await _session.Contracts.SaveAsync(contract);

        await _session.Contracts.SaveAsync(contract with
        {
            TermEnd = new DateOnly(2027, 12, 31),
            ManualNoticeDeadline = new DateOnly(2027, 9, 1),
            ManualNoticeReason = "Erfundene Sondervereinbarung",
            Notes = "Notizen werden nicht protokolliert",
        });

        var log = await _session.Contracts.GetChangeLogAsync(contract.Id);

        Assert.Equal("Erstellt", log[0].Action);
        Assert.All(log, entry => Assert.Equal("ERFUNDENER-RECHNER", entry.ComputerName));

        var termEnd = Assert.Single(log, entry => entry.Field == "Laufzeitende");
        Assert.Equal("2026-12-31", termEnd.OldValue);
        Assert.Equal("2027-12-31", termEnd.NewValue);

        var manual = Assert.Single(log, entry => entry.Field == "Manueller Kündigungstermin");
        Assert.Null(manual.OldValue);
        Assert.Equal("2027-09-01", manual.NewValue);
        Assert.Equal("Erfundene Sondervereinbarung", manual.Reason);

        Assert.DoesNotContain(log, entry => entry.Field == "Notizen");
    }

    [Fact]
    public async Task Update_WithoutChanges_WritesNoChangeEntries()
    {
        var contract = FullContract();
        await _session.Contracts.SaveAsync(contract);
        await _session.Contracts.SaveAsync(contract);

        var log = await _session.Contracts.GetChangeLogAsync(contract.Id);

        Assert.Single(log);
    }

    [Fact]
    public async Task Update_ReplacesCostItems()
    {
        var contract = FullContract();
        await _session.Contracts.SaveAsync(contract);

        await _session.Contracts.SaveAsync(contract with
        {
            CostItems = [CostItem.Create("Erfundene neue Position", 10m, "CHF", TaxTreatment.Gross, BillingInterval.Monthly)],
        });

        var loaded = await _session.Contracts.GetAsync(contract.Id);
        var item = Assert.Single(loaded!.CostItems);
        Assert.Equal("Erfundene neue Position", item.Description);
    }
}
