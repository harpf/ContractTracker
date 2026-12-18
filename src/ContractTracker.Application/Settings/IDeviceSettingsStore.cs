using ContractTracker.Application.Formatting;

namespace ContractTracker.Application.Settings;

public interface IDeviceSettingsStore
{
    Task<DeviceSettings> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(DeviceSettings settings, CancellationToken cancellationToken = default);
}

public sealed record DeviceSettings(
    NumberFormatPreference NumberFormat,
    string? LastWorkspacePath = null)
{
    public static DeviceSettings Default { get; } = new(NumberFormatPreference.Switzerland);
}
