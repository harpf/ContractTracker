using System.Text.Json;
using System.Text.Json.Serialization;
using ContractTracker.Application.Settings;

namespace ContractTracker.Infrastructure.Settings;

public sealed class JsonDeviceSettingsStore : IDeviceSettingsStore, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _settingsPath;

    // Schnelle Umschaltungen in der Oberfläche lösen mehrere Speichervorgänge aus; sie
    // laufen nacheinander, damit der zuletzt gewählte Wert gewinnt.
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    public JsonDeviceSettingsStore(string settingsPath)
    {
        if (string.IsNullOrWhiteSpace(settingsPath))
        {
            throw new ArgumentException("Einstellungspfad ist erforderlich.", nameof(settingsPath));
        }

        _settingsPath = Path.GetFullPath(settingsPath);
    }

    public async Task<DeviceSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_settingsPath))
        {
            return DeviceSettings.Default;
        }

        try
        {
            await using var stream = File.OpenRead(_settingsPath);
            return await JsonSerializer.DeserializeAsync<DeviceSettings>(stream, JsonOptions, cancellationToken)
                ?? DeviceSettings.Default;
        }
        catch (JsonException)
        {
            return DeviceSettings.Default;
        }
    }

    public async Task SaveAsync(
        DeviceSettings settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var directory = Path.GetDirectoryName(_settingsPath)!;
        var temporaryPath = $"{_settingsPath}.{Guid.NewGuid():N}.tmp";

        await _saveLock.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(directory);

            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, settings, JsonOptions, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, _settingsPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }

            _saveLock.Release();
        }
    }

    public void Dispose() => _saveLock.Dispose();
}
