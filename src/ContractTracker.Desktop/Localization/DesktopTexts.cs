using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.Localization;

/// <summary>Texte der Oberfläche aus <c>Resources/DesktopTexts.resx</c> (Deutsch) und <c>.en.resx</c>.</summary>
public static class DesktopTexts
{
    public static TextResources Resources { get; } =
        new("ContractTracker.Desktop.Resources.DesktopTexts", typeof(DesktopTexts).Assembly);

    public static string Get(string key) => Resources.Get(key);

    public static string Format(string key, params object?[] args) => Resources.Format(key, args);
}
