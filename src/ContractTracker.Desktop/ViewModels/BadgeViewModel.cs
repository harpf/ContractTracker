using System;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>
/// Darstellung einer Kategorie als Badge. <see cref="IsSelected"/> dient der Auswahl in
/// der Vertragsmaske, <see cref="IsConfirmingDelete"/> der Löschbestätigung.
/// </summary>
public sealed partial class BadgeViewModel : ObservableObject
{
    public BadgeViewModel(Category? category, bool isSelected = false)
    {
        Category = category;
        IsSelected = isSelected;
        var (background, foreground) = BadgePalette.Colors(category?.Color);
        Background = new SolidColorBrush(background);
        Foreground = new SolidColorBrush(foreground);
    }

    public Category? Category { get; }

    public string Name => Category?.Name ?? Application.Contracts.ContractTimelineService.WithoutCategory;

    public IBrush Background { get; }

    public IBrush Foreground { get; }

    [ObservableProperty] public partial bool IsSelected { get; set; }

    [ObservableProperty] public partial bool IsConfirmingDelete { get; set; }

    public IRelayCommand? DeleteCommand { get; init; }

    [RelayCommand]
    private void AskDelete() => IsConfirmingDelete = true;

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;
}

public static class BadgePalette
{
    /// <summary>Hintergrund- und Schriftfarbe je Badge-Farbe; leer steht für „Ohne Kategorie".</summary>
    public static (Color Background, Color Foreground) Colors(CategoryColor? color) => color switch
    {
        CategoryColor.Teal => (Color.Parse("#DCEDE8"), Color.Parse("#173E39")),
        CategoryColor.Blue => (Color.Parse("#DCE7F7"), Color.Parse("#1D3E6E")),
        CategoryColor.Violet => (Color.Parse("#E8E0F5"), Color.Parse("#47307A")),
        CategoryColor.Rose => (Color.Parse("#F7DCE2"), Color.Parse("#7A2338")),
        CategoryColor.Amber => (Color.Parse("#F7EBD3"), Color.Parse("#6B4E16")),
        CategoryColor.Green => (Color.Parse("#E0F0DA"), Color.Parse("#2D5A1F")),
        CategoryColor.Slate => (Color.Parse("#E4E8EB"), Color.Parse("#3A4650")),
        _ => (Color.Parse("#EEF0EF"), Color.Parse("#5D6B69")),
    };

    public static string Label(CategoryColor color) => color switch
    {
        CategoryColor.Teal => "Petrol",
        CategoryColor.Blue => "Blau",
        CategoryColor.Violet => "Violett",
        CategoryColor.Rose => "Rosa",
        CategoryColor.Amber => "Ocker",
        CategoryColor.Green => "Grün",
        CategoryColor.Slate => "Grau",
        _ => color.ToString(),
    };

    public static IBrush Swatch(CategoryColor color) => new SolidColorBrush(Colors(color).Foreground);
}

public sealed record ColorOption(CategoryColor Value, string Label)
{
    // Berechnet statt gespeichert, damit der Vergleich nur Wert und Text berücksichtigt.
    public IBrush Swatch => BadgePalette.Swatch(Value);

    public override string ToString() => Label;
}
