using ContractTracker.Application.Contracts;
using ContractTracker.Application.Workspaces;
using ContractTracker.Desktop.ViewModels;
using ContractTracker.Domain.Contracts;
using ContractTracker.Domain.Localization;
using ContractTracker.Infrastructure.Workspaces;

namespace ContractTracker.Desktop.Tests.Localization;

/// <summary>
/// Das Protokoll wird auf Deutsch gespeichert und erst beim Anzeigen übersetzt. Die Tests
/// schreiben über das echte Repository, damit neue Feldnamen ohne Übersetzung auffallen.
/// </summary>
[Collection(LanguageTestGroup.Name)]
public sealed class ChangeLogTextTests : LanguageTestBase, IAsyncLifetime
{
    private const string Password = "correct horse battery staple";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "ContractTracker.Tests", Guid.NewGuid().ToString("N"));
    private readonly SqlCipherWorkspaceDatabase _database = new(TimeProvider.System, "ERFUNDENER-RECHNER", Path.Combine(Path.GetTempPath(), "ContractTracker.Tests", "lokal-desktop-" + Environment.ProcessId));
    private IWorkspaceSession _session = null!;

    public async Task InitializeAsync() => _session = await _database.CreateAsync(_directory, Password);

    public async Task DisposeAsync()
    {
        await _session.DisposeAsync();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private async Task<IReadOnlyList<ChangeLogEntry>> SaveWithAllLoggedChangesAsync()
    {
        var before = Contract.CreateNew("Erfundener Partner AG", "Erfundene Jahreslizenz") with
        {
            TermStart = new DateOnly(2026, 1, 1),
            TermEnd = new DateOnly(2026, 12, 31),
            NoticePeriod = new Duration(3, TimeUnit.Months),
            NoticeReference = NoticeReference.EndOfTerm,
            RenewalType = RenewalType.None,
        };
        await _session.Contracts.SaveAsync(before);

        var after = before with
        {
            Status = ContractStatus.Active,
            TermStart = new DateOnly(2027, 1, 1),
            TermEnd = null,
            IsOpenEnded = true,
            NoticePeriod = new Duration(1, TimeUnit.Years),
            NoticeReference = NoticeReference.SpecificDate,
            NoticeReferenceDate = new DateOnly(2027, 6, 30),
            RenewalType = RenewalType.Automatic,
            RenewalPeriod = new Duration(2, TimeUnit.Weeks),
            ManualNoticeDeadline = new DateOnly(2027, 3, 31),
            ManualNoticeReason = "Erfundene Begründung",
            WarrantyStart = new DateOnly(2026, 1, 1),
            WarrantyEnd = new DateOnly(2028, 1, 1),
            PaymentMethod = PaymentMethod.CreditCard,
            Card = new PaymentCard("Erfundene Karte", "Erfundene Person", "4242", 12, 2029),
        };
        await _session.Contracts.SaveAsync(after);
        return await _session.Contracts.GetChangeLogAsync(before.Id);
    }

    [Fact]
    public async Task EveryLoggedField_AndAction_IsTranslated()
    {
        var log = await SaveWithAllLoggedChangesAsync();
        TextCulture.Set(AppLanguage.English);

        var fields = log.Where(entry => entry.Field is not null).Select(entry => entry.Field!).Distinct().ToArray();
        Assert.True(fields.Length >= 15, $"Nur {fields.Length} Felder protokolliert: {string.Join(", ", fields)}");

        // „Status" heisst in beiden Sprachen gleich.
        Assert.All(fields.Where(field => field != "Status"), field => Assert.NotEqual(field, ChangeLogText.Field(field)));
        Assert.All(log.Select(entry => entry.Action).Distinct(), action => Assert.NotEqual(action, ChangeLogText.Action(action)));
    }

    [Fact]
    public async Task StoredGermanValues_AreShownInEnglish()
    {
        var log = await SaveWithAllLoggedChangesAsync();
        TextCulture.Set(AppLanguage.English);

        string Shown(string field) => ChangeLogText.Describe(log.Single(entry => entry.Field == field));

        Assert.Contains("Notice period: 3 months → 1 year", Shown("Kündigungsfrist"), StringComparison.Ordinal);
        Assert.Contains("Renewal period: empty → 2 weeks", Shown("Verlängerungsdauer"), StringComparison.Ordinal);
        Assert.Contains("Open-ended: no → yes", Shown("Unbefristet"), StringComparison.Ordinal);
        Assert.Contains("valid until 12/2029", Shown("Karte"), StringComparison.Ordinal);
        Assert.Contains("•••• 4242", Shown("Karte"), StringComparison.Ordinal);
        Assert.Contains("Reason: Erfundene Begründung", Shown("Manueller Kündigungstermin"), StringComparison.Ordinal);
        Assert.Contains("Thu, 31/12/2026", Shown("Laufzeitende"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GermanDisplay_MatchesTheStoredText()
    {
        var log = await SaveWithAllLoggedChangesAsync();
        TextCulture.Set(AppLanguage.German);

        var shown = ChangeLogText.Describe(log.Single(entry => entry.Field == "Kündigungsfrist"));

        Assert.Contains("Kündigungsfrist: 3 Monate → 1 Jahr", shown, StringComparison.Ordinal);
    }
}
