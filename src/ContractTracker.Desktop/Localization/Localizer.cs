using System;
using System.ComponentModel;
using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.Localization;

/// <summary>
/// Bindungsquelle für Oberflächentexte. Bei einem Sprachwechsel meldet sie alle Texte als
/// geändert, damit die Oberfläche ohne Neustart umschaltet.
/// </summary>
public sealed class Localizer : INotifyPropertyChanged
{
    private Localizer()
    {
        TextCulture.Changed += OnLanguageChanged;
    }

    public static Localizer Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => DesktopTexts.Get(key);

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
