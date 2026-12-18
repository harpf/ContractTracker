using ContractTracker.Application.Formatting;
using ContractTracker.Application.Settings;
using ContractTracker.Infrastructure.Settings;

namespace ContractTracker.Infrastructure.Tests.Settings;

public sealed class JsonDeviceSettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "ContractTracker.Tests",
        Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Load_WhenFileDoesNotExist_ReturnsSwissDefault()
    {
        using var store = new JsonDeviceSettingsStore(Path.Combine(_directory, "settings.json"));

        var settings = await store.LoadAsync();

        Assert.Equal(NumberFormatPreference.Switzerland, settings.NumberFormat);
    }

    [Fact]
    public async Task SaveAndLoad_PreservesGermanNumberFormat()
    {
        var path = Path.Combine(_directory, "settings.json");
        using var store = new JsonDeviceSettingsStore(path);

        await store.SaveAsync(new DeviceSettings(NumberFormatPreference.Germany, "/erfundener/arbeitsbereich"));
        var settings = await store.LoadAsync();

        Assert.Equal(NumberFormatPreference.Germany, settings.NumberFormat);
        Assert.Equal("/erfundener/arbeitsbereich", settings.LastWorkspacePath);
        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task Load_WhenFileIsCorrupt_ReturnsDefault()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "settings.json");
        await File.WriteAllTextAsync(path, "{ kein gültiges JSON");
        using var store = new JsonDeviceSettingsStore(path);

        var settings = await store.LoadAsync();

        Assert.Equal(DeviceSettings.Default, settings);
    }

    [Fact]
    public async Task Save_ConcurrentCalls_LeaveValidFileAndNoTemporaryFiles()
    {
        var path = Path.Combine(_directory, "settings.json");
        using var store = new JsonDeviceSettingsStore(path);

        await Task.WhenAll(Enumerable.Range(0, 20).Select(index => store.SaveAsync(new DeviceSettings(
            index % 2 == 0 ? NumberFormatPreference.Germany : NumberFormatPreference.Switzerland,
            $"/erfundener/arbeitsbereich/{index}"))));

        var settings = await store.LoadAsync();
        Assert.StartsWith("/erfundener/arbeitsbereich/", settings.LastWorkspacePath, StringComparison.Ordinal);
        Assert.Equal(["settings.json"], Directory.GetFiles(_directory).Select(Path.GetFileName));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
