using System.Threading.Tasks;

namespace ContractTracker.Desktop.Services;

public enum UpdateCheckState
{
    UpToDate,
    Available,
    NotInstalled,
    Failed,
    Installing,
    InstallFailed,
}

/// <summary>
/// Ergebnis ohne fertigen Text: Die Oberfläche formuliert die Meldung in der App-Sprache
/// und kann sie beim Sprachwechsel neu aufbauen.
/// </summary>
public sealed record UpdateCheckResult(UpdateCheckState State, string? AvailableVersion = null, string? ErrorDetail = null);

/// <summary>Prüft und installiert Updates. Es wird nie ohne Bestätigung installiert.</summary>
public interface IUpdateService
{
    Task<UpdateCheckResult> CheckAsync();

    /// <summary>Lädt die gefundene Version und startet die App damit neu. Kehrt nur bei Fehlern zurück.</summary>
    Task<UpdateCheckResult> DownloadAndRestartAsync();
}
