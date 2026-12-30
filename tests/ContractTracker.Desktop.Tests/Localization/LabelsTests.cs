using ContractTracker.Desktop.ViewModels;
using ContractTracker.Domain.Contracts;
using ContractTracker.Domain.Costs;
using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.Tests.Localization;

[Collection(LanguageTestGroup.Name)]
public sealed class LabelsTests : LanguageTestBase
{
    public static TheoryData<AppLanguage> Languages => new() { AppLanguage.German, AppLanguage.English };

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryEnumValue_HasAText(AppLanguage language)
    {
        TextCulture.Set(language);

        var texts = Enum.GetValues<ContractStatus>().Select(Labels.Status)
            .Concat(Enum.GetValues<TimeUnit>().Select(Labels.Unit))
            .Concat(Enum.GetValues<NoticeReference>().Select(value => Labels.Reference(value)))
            .Concat(Enum.GetValues<RenewalType>().Select(value => Labels.Renewal(value)))
            .Concat(Enum.GetValues<PaymentMethod>().Select(value => Labels.Payment(value)))
            .Concat(Enum.GetValues<TaxTreatment>().Select(Labels.Tax))
            .Concat(Enum.GetValues<BillingInterval>().Select(Labels.Interval))
            .Concat(Enum.GetValues<CategoryColor>().Select(BadgePalette.Label))
            .Concat(Enum.GetValues<ContractTracker.Application.Workspaces.BackupReason>().Select(BackupRowViewModel.ReasonText))
            .ToArray();

        Assert.All(texts, text => Assert.False(text.StartsWith('['), $"Fehlender Text: {text}"));
    }

    [Fact]
    public void Texts_FollowTheAppLanguage()
    {
        TextCulture.Set(AppLanguage.German);
        var german = Labels.Status(ContractStatus.Active);
        var germanDate = Labels.Date(new DateOnly(2026, 9, 30));

        TextCulture.Set(AppLanguage.English);
        var english = Labels.Status(ContractStatus.Active);
        var englishDate = Labels.Date(new DateOnly(2026, 9, 30));

        Assert.NotEqual(german, english);
        Assert.Equal("Mi, 30.09.2026", germanDate);
        Assert.Equal("Wed, 30/09/2026", englishDate);
    }

    [Fact]
    public void CurrencyNames_FollowTheAppLanguage()
    {
        TextCulture.Set(AppLanguage.English);
        var english = CurrencyCatalog.Find("CHF").Label;

        TextCulture.Set(AppLanguage.German);
        var german = CurrencyCatalog.Find("CHF").Label;

        Assert.StartsWith("CHF – ", english, StringComparison.Ordinal);
        Assert.StartsWith("CHF – ", german, StringComparison.Ordinal);
        Assert.NotEqual(german, english);
    }
}
