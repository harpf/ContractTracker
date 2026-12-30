using ContractTracker.Domain.Localization;

namespace ContractTracker.Infrastructure.Localization;

/// <summary>Texte aus <c>Resources/InfrastructureTexts.resx</c> (Deutsch) und <c>.en.resx</c>.</summary>
public static class InfrastructureTexts
{
    public static TextResources Resources { get; } =
        new("ContractTracker.Infrastructure.Resources.InfrastructureTexts", typeof(InfrastructureTexts).Assembly);

    public static string Get(string key) => Resources.Get(key);

    public static string Format(string key, params object?[] args) => Resources.Format(key, args);
}
