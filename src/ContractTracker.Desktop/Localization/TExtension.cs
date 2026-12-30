using System;
using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace ContractTracker.Desktop.Localization;

/// <summary>
/// Kurzform für übersetzte Texte in XAML: <c>Text="{l:T Overview_Title}"</c>. Die Bindung
/// folgt einem Sprachwechsel automatisch.
/// </summary>
public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key)
    {
        Key = key;
    }

    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Localizer.Instance, Mode = BindingMode.OneWay };
}
