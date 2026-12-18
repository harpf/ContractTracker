using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Velopack;
using Velopack.Exceptions;
using Velopack.Sources;

namespace ContractTracker.Desktop.Services;

/// <summary>
/// Updates aus den öffentlichen GitHub Releases. Ohne Token gilt das GitHub-Limit von
/// 60 Abfragen pro Stunde und IP-Adresse; für eine Prüfung beim Start genügt das.
/// </summary>
public sealed class VelopackUpdateService : IUpdateService
{
    private readonly UpdateManager _manager;
    private UpdateInfo? _pending;

    public VelopackUpdateService(string repositoryUrl)
    {
        _manager = new UpdateManager(new GithubSource(repositoryUrl, accessToken: null, prerelease: false));
    }

    public async Task<UpdateCheckResult> CheckAsync()
    {
        try
        {
            _pending = await _manager.CheckForUpdatesAsync();
            return _pending is null
                ? new UpdateCheckResult(UpdateCheckState.UpToDate, $"ContractTracker {AppVersion.Current} ist aktuell.")
                : new UpdateCheckResult(
                    UpdateCheckState.Available,
                    $"Version {_pending.TargetFullRelease.Version} ist verfügbar (installiert: {AppVersion.Current}).",
                    _pending.TargetFullRelease.Version.ToString());
        }
        catch (NotInstalledException)
        {
            return new UpdateCheckResult(UpdateCheckState.NotInstalled,
                "Diese App läuft nicht aus einer Installation (z. B. Start aus der Entwicklungsumgebung). Updates gibt es nur für die installierte Version.");
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException
            or TaskCanceledException or UnauthorizedAccessException)
        {
            return new UpdateCheckResult(UpdateCheckState.Failed,
                $"Update-Prüfung nicht möglich (keine Verbindung zu GitHub?): {exception.Message}");
        }
    }

    public async Task<string> DownloadAndRestartAsync()
    {
        if (_pending is null)
        {
            var check = await CheckAsync();
            if (check.State != UpdateCheckState.Available)
            {
                return check.Message;
            }
        }

        try
        {
            await _manager.DownloadUpdatesAsync(_pending!);
            _manager.ApplyUpdatesAndRestart(_pending!);
            return "Update wird installiert …";
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException
            or ChecksumFailedException or AcquireLockFailedException or UnauthorizedAccessException)
        {
            return $"Update fehlgeschlagen: {exception.Message}";
        }
    }
}
