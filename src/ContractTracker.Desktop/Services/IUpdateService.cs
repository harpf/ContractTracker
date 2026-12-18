using System.Threading.Tasks;

namespace ContractTracker.Desktop.Services;

public enum UpdateCheckState
{
    UpToDate,
    Available,
    NotInstalled,
    Failed,
}

public sealed record UpdateCheckResult(UpdateCheckState State, string Message, string? AvailableVersion = null);

/// <summary>Prüft und installiert Updates. Es wird nie ohne Bestätigung installiert.</summary>
public interface IUpdateService
{
    Task<UpdateCheckResult> CheckAsync();

    /// <summary>Lädt die gefundene Version und startet die App damit neu. Kehrt nur bei Fehlern zurück.</summary>
    Task<string> DownloadAndRestartAsync();
}
