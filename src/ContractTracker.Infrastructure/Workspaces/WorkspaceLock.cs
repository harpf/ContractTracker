using System.Diagnostics;
using System.Text.Json;
using ContractTracker.Application.Workspaces;

namespace ContractTracker.Infrastructure.Workspaces;

/// <summary>
/// Nutzungsmeldung im Arbeitsbereich: Computername, Sitzungskennung und Zeitpunkte, keine
/// fachlichen Inhalte (ADR 0002). Sie wird regelmässig erneuert; eine Meldung, die länger
/// als <see cref="StaleAfter"/> nicht erneuert wurde, gilt als veraltet. Stammt sie vom
/// eigenen Computer und läuft der eintragende Prozess nicht mehr (Absturz), ist sie sofort
/// veraltet. <see cref="ProcessId"/> 0 heisst unbekannt.
/// </summary>
internal sealed record WorkspaceLock(string ComputerName, Guid SessionId, DateTimeOffset StartedUtc, DateTimeOffset RenewedUtc, int ProcessId = 0)
{
    public const string FileName = "contracttracker.lock";

    /// <summary>Erneuerung alle zwei Minuten; Sync-Dienste übertragen oft mit Minuten Verzögerung.</summary>
    public static readonly TimeSpan RenewInterval = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(15);

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public bool IsStale(DateTimeOffset nowUtc, string ownComputerName) =>
        nowUtc - RenewedUtc > StaleAfter
        || (ProcessId > 0
            && string.Equals(ComputerName, ownComputerName, StringComparison.OrdinalIgnoreCase)
            && !IsProcessRunning(ProcessId));

    public WorkspaceUsage ToUsage(DateTimeOffset nowUtc, string ownComputerName) =>
        new(ComputerName, StartedUtc, RenewedUtc, IsStale(nowUtc, ownComputerName));

    private static bool IsProcessRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    public static string PathIn(string workspacePath) => Path.Combine(workspacePath, FileName);

    /// <summary>Liest die Meldung; eine unlesbare Datei gilt als fremde, veraltete Meldung.</summary>
    public static WorkspaceLock? Read(string workspacePath)
    {
        var path = PathIn(workspacePath);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<WorkspaceLock>(File.ReadAllText(path), JsonOptions)
                ?? Unreadable();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return Unreadable();
        }
    }

    /// <summary>Schreibt atomar über eine temporäre Datei, damit nie eine halbe Meldung sichtbar ist.</summary>
    public void Write(string workspacePath)
    {
        var path = PathIn(workspacePath);
        var temporary = Path.Combine(workspacePath, $".{FileName}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>Entfernt die Meldung nur, wenn sie noch zu dieser Sitzung gehört.</summary>
    public static void DeleteIfOwned(string workspacePath, Guid sessionId)
    {
        if (Read(workspacePath)?.SessionId == sessionId)
        {
            File.Delete(PathIn(workspacePath));
        }
    }

    private static WorkspaceLock Unreadable() =>
        new("?", Guid.Empty, DateTimeOffset.MinValue, DateTimeOffset.MinValue);
}
