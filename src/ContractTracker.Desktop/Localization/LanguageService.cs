using System.Globalization;
using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.Localization;

public static class LanguageService
{
    /// <summary>Ohne gespeicherte Wahl: Deutsch, wenn Windows deutsch ist, sonst Englisch.</summary>
    public static AppLanguage FromSystem() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? AppLanguage.German : AppLanguage.English;

    /// <summary>Setzt die App-Sprache und die Kultur für Datumsfelder und Kalender.</summary>
    public static void Apply(AppLanguage language)
    {
        TextCulture.Set(language);
        var culture = TextCulture.For(language);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }
}
