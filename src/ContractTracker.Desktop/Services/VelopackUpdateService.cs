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
                ? new UpdateCheckResult(UpdateCheckState.UpToDate)
                : new UpdateCheckResult(UpdateCheckState.Available, _pending.TargetFullRelease.Version.ToString());
        }
        catch (NotInstalledException)
        {
            return new UpdateCheckResult(UpdateCheckState.NotInstalled);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException
            or TaskCanceledException or UnauthorizedAccessException)
        {
            return new UpdateCheckResult(UpdateCheckState.Failed, ErrorDetail: exception.Message);
        }
    }

    public async Task<UpdateCheckResult> DownloadAndRestartAsync()
    {
        if (_pending is null)
        {
            var check = await CheckAsync();
            if (check.State != UpdateCheckState.Available)
            {
                return check;
            }
        }

        try
        {
            await _manager.DownloadUpdatesAsync(_pending!);
            _manager.ApplyUpdatesAndRestart(_pending!);
            return new UpdateCheckResult(UpdateCheckState.Installing, _pending!.TargetFullRelease.Version.ToString());
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidOperationException
            or ChecksumFailedException or AcquireLockFailedException or UnauthorizedAccessException)
        {
            return new UpdateCheckResult(UpdateCheckState.InstallFailed, ErrorDetail: exception.Message);
        }
    }
}
