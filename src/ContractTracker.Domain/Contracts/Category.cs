namespace ContractTracker.Domain.Contracts;

/// <summary>Farbe eines Badges; nur Darstellung, ohne fachliche Bedeutung.</summary>
public enum CategoryColor
{
    Teal,
    Blue,
    Violet,
    Rose,
    Amber,
    Green,
    Slate,
}

/// <summary>
/// Kategorie als Badge. Sie wird einmal angelegt und Verträgen per Auswahl zugeordnet.
/// </summary>
public sealed record Category
{
    public const int MaxNameLength = 40;

    private Category(Guid id, string name, CategoryColor color)
    {
        Id = id;
        Name = name;
        Color = color;
    }

    public Guid Id { get; }
    public string Name { get; }
    public CategoryColor Color { get; }

    public static Category Create(Guid id, string name, CategoryColor color)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("Der Name der Kategorie ist erforderlich.", nameof(name));
        }

        if (trimmed.Length > MaxNameLength)
        {
            throw new ArgumentException($"Der Name der Kategorie darf höchstens {MaxNameLength} Zeichen lang sein.", nameof(name));
        }

        if (!Enum.IsDefined(color))
        {
            throw new ArgumentOutOfRangeException(nameof(color));
        }

        return new Category(id, trimmed, color);
    }
}
