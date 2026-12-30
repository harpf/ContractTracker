using System.Globalization;

namespace ContractTracker.Domain.Localization;

public enum AppLanguage
{
    German,
    English,
}

/// <summary>
/// Sprache aller Texte der App, die Meldungen der Fachlogik eingeschlossen. Bewusst
/// unabhängig von der Sprache des Betriebssystems, damit Anzeige und Tests nicht von der
/// Rechnereinstellung abhängen. Gesetzt wird sie nur von der Oberfläche.
/// </summary>
public static class TextCulture
{
    public static CultureInfo German { get; } = CultureInfo.GetCultureInfo("de-CH");

    public static CultureInfo English { get; } = CultureInfo.GetCultureInfo("en-GB");

    public static AppLanguage Language { get; private set; } = AppLanguage.German;

    public static CultureInfo Current => For(Language);

    public static event EventHandler? Changed;

    public static CultureInfo For(AppLanguage language) => language == AppLanguage.English ? English : German;

    public static void Set(AppLanguage language)
    {
        if (language == Language)
        {
            return;
        }

        Language = language;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Datum mit Wochentag, z. B. „Mi, 30.09.2026" bzw. „Wed, 30/09/2026".</summary>
    public static string FormatDate(DateOnly date) =>
        date.ToString("ddd, " + Current.DateTimeFormat.ShortDatePattern, Current);
}
