using ContractTracker.Domain.Localization;

namespace ContractTracker.Application.Localization;

/// <summary>Texte aus <c>Resources/ApplicationTexts.resx</c> (Deutsch) und <c>.en.resx</c>.</summary>
public static class ApplicationTexts
{
    public static TextResources Resources { get; } =
        new("ContractTracker.Application.Resources.ApplicationTexts", typeof(ApplicationTexts).Assembly);

    public static string Get(string key) => Resources.Get(key);

    public static string Format(string key, params object?[] args) => Resources.Format(key, args);
}
