using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ContractTracker.Desktop.Tests.Localization;

/// <summary>
/// Prüft die resx-Paare im Quellcode: Fehlt ein englischer Text, fiele die App sonst still
/// auf Deutsch zurück; fehlt ein Schlüssel ganz, erschiene „[Schlüssel]".
/// </summary>
public sealed partial class ResourceFileTests
{
    private static readonly string Root = FindRepositoryRoot();

    private static readonly string[] Bases =
    [
        "src/ContractTracker.Domain/Resources/DomainTexts",
        "src/ContractTracker.Application/Resources/ApplicationTexts",
        "src/ContractTracker.Infrastructure/Resources/InfrastructureTexts",
        "src/ContractTracker.Desktop/Resources/DesktopTexts",
    ];

    public static TheoryData<string> ResourceBases
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var resourceBase in Bases)
            {
                data.Add(resourceBase);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(ResourceBases))]
    public void GermanAndEnglish_HaveTheSameKeys(string resourceBase)
    {
        var german = Read(resourceBase + ".resx");
        var english = Read(resourceBase + ".en.resx");

        Assert.Empty(german.Keys.Except(english.Keys).Order(StringComparer.Ordinal));
        Assert.Empty(english.Keys.Except(german.Keys).Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(ResourceBases))]
    public void Texts_AreNotEmpty_AndUseTheSamePlaceholders(string resourceBase)
    {
        var german = Read(resourceBase + ".resx");
        var english = Read(resourceBase + ".en.resx");

        foreach (var (key, text) in german)
        {
            Assert.False(string.IsNullOrWhiteSpace(text), $"Leerer deutscher Text: {key}");
            Assert.False(string.IsNullOrWhiteSpace(english[key]), $"Leerer englischer Text: {key}");
            Assert.True(
                Placeholders(text).SetEquals(Placeholders(english[key])),
                $"Platzhalter unterscheiden sich bei {key}: '{text}' / '{english[key]}'");
        }
    }

    [Fact]
    public void GermanTexts_UseSwissSpelling()
    {
        foreach (var resourceBase in Bases)
        {
            foreach (var (key, text) in Read(resourceBase + ".resx"))
            {
                Assert.False(text.Contains('ß', StringComparison.Ordinal), $"'ß' statt 'ss' bei {key}");
            }
        }
    }

    [Fact]
    public void EveryKeyUsedInCode_Exists()
    {
        var keys = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
        {
            ["DomainTexts"] = Read("src/ContractTracker.Domain/Resources/DomainTexts.resx").Keys.ToHashSet(StringComparer.Ordinal),
            ["ApplicationTexts"] = Read("src/ContractTracker.Application/Resources/ApplicationTexts.resx").Keys.ToHashSet(StringComparer.Ordinal),
            ["InfrastructureTexts"] = Read("src/ContractTracker.Infrastructure/Resources/InfrastructureTexts.resx").Keys.ToHashSet(StringComparer.Ordinal),
            ["DesktopTexts"] = Read("src/ContractTracker.Desktop/Resources/DesktopTexts.resx").Keys.ToHashSet(StringComparer.Ordinal),
        };

        var missing = new List<string>();
        var checkedUses = 0;
        foreach (var file in SourceFiles("*.cs"))
        {
            var source = File.ReadAllText(file);
            foreach (Match match in CodeKeyPattern().Matches(source))
            {
                checkedUses++;
                var key = match.Groups["key"].Value;
                if (!keys[match.Groups["class"].Value].Contains(key))
                {
                    missing.Add($"{Path.GetRelativePath(Root, file)}: {match.Groups["class"].Value} {key}");
                }
            }
        }

        foreach (var file in SourceFiles("*.axaml"))
        {
            foreach (Match match in XamlKeyPattern().Matches(File.ReadAllText(file)))
            {
                checkedUses++;
                if (!keys["DesktopTexts"].Contains(match.Groups["key"].Value))
                {
                    missing.Add($"{Path.GetRelativePath(Root, file)}: {match.Groups["key"].Value}");
                }
            }
        }

        Assert.True(checkedUses > 300, $"Nur {checkedUses} Verwendungen gefunden; stimmt das Suchmuster noch?");
        Assert.Empty(missing);
    }

    private static IEnumerable<string> SourceFiles(string pattern) =>
        Directory.EnumerateFiles(Path.Combine(Root, "src"), pattern, SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static Dictionary<string, string> Read(string relativePath) =>
        XDocument.Load(Path.Combine(Root, relativePath))
            .Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string?)data.Element("value") ?? string.Empty, StringComparer.Ordinal);

    private static HashSet<string> Placeholders(string text) =>
        PlaceholderPattern().Matches(text).Select(match => match.Value).ToHashSet(StringComparer.Ordinal);

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ContractTracker.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Repository-Wurzel mit ContractTracker.slnx nicht gefunden.");
    }

    // Get("Key"), Format("Key", …), GetIn("Key", …) und FormatIn(culture, "Key", …) mit festem Schlüssel.
    [GeneratedRegex(@"(?<class>DomainTexts|ApplicationTexts|InfrastructureTexts|DesktopTexts)\.(?:Get|Format|GetIn|FormatIn)\((?:[^""()]*,\s*)?""(?<key>[A-Za-z0-9_.]+)""")]
    private static partial Regex CodeKeyPattern();

    [GeneratedRegex(@"\{l:T (?<key>[A-Za-z0-9_]+)\}")]
    private static partial Regex XamlKeyPattern();

    [GeneratedRegex(@"\{[0-9]+(?:[,:][^}]*)?\}")]
    private static partial Regex PlaceholderPattern();
}
