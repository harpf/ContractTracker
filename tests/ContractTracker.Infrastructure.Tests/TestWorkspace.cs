using ContractTracker.Infrastructure.Workspaces;

namespace ContractTracker.Infrastructure.Tests;

/// <summary>
/// Lokaler Ordner für Arbeitskopien und den zuletzt bekannten Datenstand in Tests – nie das
/// echte %LocalAppData%.
/// </summary>
internal static class TestWorkspace
{
    public static string LocalRoot { get; } = Path.Combine(
        Path.GetTempPath(), "ContractTracker.Tests", "lokal-" + Environment.ProcessId);

    public static SqlCipherWorkspaceDatabase NewDatabase(string computerName = "ERFUNDENER-RECHNER", TimeProvider? timeProvider = null) =>
        new(timeProvider ?? TimeProvider.System, computerName, LocalRoot);
}
