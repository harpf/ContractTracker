using System.Globalization;
using System.Reflection;
using System.Resources;

namespace ContractTracker.Domain.Localization;

/// <summary>Zugriff auf ein resx-Paar (Deutsch als Grundsprache, Englisch als Satellit).</summary>
public sealed class TextResources
{
    private readonly ResourceManager _resources;

    public TextResources(string baseName, Assembly assembly)
    {
        _resources = new ResourceManager(baseName, assembly);
    }

    /// <summary>Text in der App-Sprache (<see cref="TextCulture"/>), nicht in der Rechnersprache.</summary>
    public string Get(string key) => GetIn(key, TextCulture.Current);

    /// <summary>Text in einer bestimmten Sprache, z. B. für gespeicherte Werte oder Tests.</summary>
    public string GetIn(string key, CultureInfo culture) => _resources.GetString(key, culture) ?? $"[{key}]";

    public string Format(string key, params object?[] args) => string.Format(TextCulture.Current, Get(key), args);

    public string FormatIn(CultureInfo culture, string key, params object?[] args) =>
        string.Format(culture, GetIn(key, culture), args);
}
