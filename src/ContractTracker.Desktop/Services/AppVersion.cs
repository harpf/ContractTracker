using System.Linq;
using System.Reflection;

namespace ContractTracker.Desktop.Services;

public static class AppVersion
{
    /// <summary>Version aus Directory.Build.props, ohne angehängte Commit-Kennung.</summary>
    public static string Current { get; } = ReadVersion();

    /// <summary>Repository, aus dessen Releases Updates bezogen werden (Directory.Build.props).</summary>
    public static string UpdateRepositoryUrl { get; } = typeof(AppVersion).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == "UpdateRepositoryUrl")?.Value ?? string.Empty;

    private static string ReadVersion()
    {
        var informational = typeof(AppVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(informational))
        {
            return typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? "unbekannt";
        }

        var plus = informational.IndexOf('+', System.StringComparison.Ordinal);
        return plus < 0 ? informational : informational[..plus];
    }
}
