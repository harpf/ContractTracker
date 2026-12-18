using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>
/// Währungen für die Auswahl. Die Codes und Namen stammen aus den Länderdaten von .NET;
/// häufig genutzte Währungen stehen oben.
/// </summary>
public static class CurrencyCatalog
{
    private static readonly string[] Preferred = ["CHF", "EUR", "USD", "GBP"];

    public static IReadOnlyList<SelectionOption<string>> Options { get; } = Create();

    public static SelectionOption<string> Find(string code) =>
        Options.FirstOrDefault(option => option.Value == code) ?? new SelectionOption<string>(code, code);

    private static List<SelectionOption<string>> Create()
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

            // Deutsche Bezeichnung bevorzugen, sonst die englische.
            if (culture.TwoLetterISOLanguageName == "de")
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
