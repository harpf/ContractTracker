using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>
/// Währungen für die Auswahl. Die Codes und Namen stammen aus den Länderdaten von .NET;
/// häufig genutzte Währungen stehen oben. Die Namen folgen der App-Sprache.
/// </summary>
public static class CurrencyCatalog
{
    private static readonly string[] Preferred = ["CHF", "EUR", "USD", "GBP"];

    private static readonly Dictionary<AppLanguage, IReadOnlyList<SelectionOption<string>>> Cache = [];

    public static IReadOnlyList<SelectionOption<string>> Options
    {
        get
        {
            var language = TextCulture.Language;
            lock (Cache)
            {
                if (!Cache.TryGetValue(language, out var options))
                {
                    options = Create(language);
                    Cache[language] = options;
                }

                return options;
            }
        }
    }

    public static SelectionOption<string> Find(string code) =>
        Options.FirstOrDefault(option => option.Value == code) ?? new SelectionOption<string>(code, code);

    private static List<SelectionOption<string>> Create(AppLanguage language)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            RegionInfo region;
            try
            {
                region = new RegionInfo(culture.Name);
            }
            catch (ArgumentException)
            {
                continue;
            }

            var code = region.ISOCurrencySymbol;
            if (code.Length != 3 || !code.All(char.IsAsciiLetterUpper))
            {
                continue;
            }

            // Auf Deutsch die deutsche Bezeichnung bevorzugen, sonst die englische.
            if (language == AppLanguage.German && culture.TwoLetterISOLanguageName == "de")
            {
                names[code] = region.CurrencyNativeName;
            }
            else
            {
                names.TryAdd(code, region.CurrencyEnglishName);
            }
        }

        SelectionOption<string> Option(string code) =>
            new(code, names.TryGetValue(code, out var name) ? $"{code} – {name}" : code);

        return Preferred
            .Select(Option)
            .Concat(names.Keys
                .Where(code => !Preferred.Contains(code))
                .Order(StringComparer.Ordinal)
                .Select(Option))
            .ToList();
    }
}
