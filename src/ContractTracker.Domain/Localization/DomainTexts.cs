using System.Globalization;

namespace ContractTracker.Domain.Localization;

/// <summary>Texte der Fachlogik aus <c>Resources/DomainTexts.resx</c> (Deutsch) und <c>.en.resx</c>.</summary>
public static class DomainTexts
{
    private static readonly TextResources Resources =
        new("ContractTracker.Domain.Resources.DomainTexts", typeof(DomainTexts).Assembly);

    public static string Get(string key) => Resources.Get(key);

    public static string GetIn(string key, CultureInfo culture) => Resources.GetIn(key, culture);

    public static string Format(string key, params object?[] args) => Resources.Format(key, args);

    public static string FormatIn(CultureInfo culture, string key, params object?[] args) => Resources.FormatIn(culture, key, args);
}
