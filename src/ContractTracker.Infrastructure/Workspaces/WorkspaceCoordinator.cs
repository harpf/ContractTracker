using System.Globalization;
using System.Security.Cryptography;
using ContractTracker.Application.Workspaces;
using ContractTracker.Infrastructure.Localization;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

/// <summary>
/// Verbindet die lokale Arbeitskopie mit der kanonischen Datei im Arbeitsbereich
/// (ADR 0002): Nutzungsmeldung, Rückschreiben nach jeder Änderung über eine temporäre
/// Datei mit anschliessendem Umbenennen, Versionsprüfung vor dem Rückschreiben und
/// Konfliktkopien statt stillem Überschreiben. Alle Methoden laufen im
/// <see cref="SqliteGate"/> der Sitzung, also nie gleichzeitig.
/// </summary>
internal sealed class WorkspaceCoordinator
{
    public const string DatabaseFileName = "contracttracker.db";
    public const string ConflictFolderName = "Konflikte";

    private readonly SqliteConnection _connection;
    private readonly TimeProvider _timeProvider;
    private readonly string _computerName;
    private readonly LocalWorkspaceState _localState;
    private string _expectedHash;
    private bool _pendingWriteBack;

    public WorkspaceCoordinator(
        SqliteConnection connection,
        string workspacePath,
        string workingCopyPath,
        string expectedHash,
        Guid sessionId,
        TimeProvider timeProvider,
        string computerName,
        LocalWorkspaceState localState)
    {
        _connection = connection;
        WorkspacePath = workspacePath;
        WorkingCopyPath = workingCopyPath;
        _expectedHash = expectedHash;
        SessionId = sessionId;
        _timeProvider = timeProvider;
        _computerName = computerName;
        _localState = localState;
    }

    public string WorkspacePath { get; }

    public string WorkingCopyPath { get; }

    public string CanonicalPath => Path.Combine(WorkspacePath, DatabaseFileName);

    public Guid SessionId { get; }

    public ReadOnlyReason ReadOnlyReason { get; private set; }

    public WorkspaceUsage? OtherUsage { get; private set; }

    public bool HasConflict { get; private set; }

    public DateTimeOffset? LastSavedUtc { get; private set; }

    /// <summary>Wird nach jedem erfolgreichen Rückschreiben aufgerufen (tägliche Sicherung).</summary>
    public Func<Task>? AfterWriteBackAsync { get; set; }

    public event EventHandler? StateChanged;

    private DateTimeOffset Now => _timeProvider.GetUtcNow();

    public void EnsureWritable()
    {
        if (HasConflict)
        {
            throw new WorkspaceConflictException();
        }

        if (ReadOnlyReason != ReadOnlyReason.None)
        {
            throw new WorkspaceReadOnlyException();
        }
    }

    public async Task MakeReadOnlyAsync(ReadOnlyReason reason, WorkspaceUsage? otherUsage)
    {
        ReadOnlyReason = reason;
        OtherUsage = otherUsage;
        await using var command = _connection.CreateCommand();
        command.CommandText = "PRAGMA query_only = 1;";
        await command.ExecuteNonQueryAsync();
    }

    public void WriteOwnLock(DateTimeOffset startedUtc) =>
        new WorkspaceLock(_computerName, SessionId, startedUtc, Now, Environment.ProcessId).Write(WorkspacePath);

    /// <summary>
    /// Nach einer Änderung in der Arbeitskopie: prüfen, ob der Arbeitsbereich unverändert
    /// und noch belegt ist, dann Datenversion erhöhen und atomar zurückschreiben.
    /// </summary>
    public async Task WriteBackAsync()
    {
        _pendingWriteBack = true;
        if (HasConflict)
        {
            throw new WorkspaceConflictException();
        }

        var currentLock = WorkspaceLock.Read(WorkspacePath);
        if (currentLock is not null && currentLock.SessionId != SessionId)
        {
            // Jemand hat übernommen. Nichts überschreiben; entscheiden lassen.
            OtherUsage = currentLock.ToUsage(Now, _computerName);
            HasConflict = true;
            throw new WorkspaceConflictException();
        }

        if (!string.Equals(HashFile(CanonicalPath), _expectedHash, StringComparison.Ordinal))
        {
            HasConflict = true;
            throw new WorkspaceConflictException();
        }

        var dataVersion = await IncrementDataVersionAsync();
        try
        {
            ReplaceCanonicalWith(WorkingCopyPath);
            if (currentLock is null)
            {
                // Meldung fehlt (z. B. vom Sync-Dienst entfernt): wieder anlegen.
                WriteOwnLock(Now);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new WorkspaceException(InfrastructureTexts.Get("Workspace.Error.WriteBack"), exception);
        }

        _pendingWriteBack = false;
        LastSavedUtc = Now;
        _localState.Remember(WorkspacePath, dataVersion);

        if (AfterWriteBackAsync is { } after)
        {
            await after();
        }
    }

    /// <summary>
    /// Löst einen Konflikt. Der verworfene Stand wird vorher als Konfliktkopie abgelegt;
    /// zurückgegeben wird deren Pfad.
    /// </summary>
    public async Task<string> ResolveConflictAsync(ConflictChoice choice, Func<string, Task> backupCanonicalAsync)
    {
        if (File.Exists(CanonicalPath))
        {
            await backupCanonicalAsync(CanonicalPath);
        }

        var currentLock = WorkspaceLock.Read(WorkspacePath);
        var foreignActive = currentLock is not null && currentLock.SessionId != SessionId && !currentLock.IsStale(Now, _computerName);

        string conflictCopy;
        if (choice == ConflictChoice.KeepMine)
        {
            if (foreignActive)
            {
                throw new WorkspaceInUseException(currentLock!.ToUsage(Now, _computerName));
            }

            conflictCopy = CopyToConflictFolder(CanonicalPath, "arbeitsbereich");
            _expectedHash = HashFile(CanonicalPath);
            HasConflict = false;
            WriteOwnLock(Now);
            await WriteBackAsync();
        }
        else
        {
            conflictCopy = CopyToConflictFolder(WorkingCopyPath, "lokal");
            await ReloadFromCanonicalAsync();
            HasConflict = false;
            _pendingWriteBack = false;
            if (foreignActive)
            {
                await MakeReadOnlyAsync(ReadOnlyReason.UsageLost, currentLock!.ToUsage(Now, _computerName));
            }
            else
            {
                WriteOwnLock(Now);
            }
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
        return conflictCopy;
    }

    /// <summary>
    /// Lesende Sitzung zum Bearbeiten wechseln: Meldung übernehmen und den aktuellen Stand
    /// laden. <c>false</c>, wenn der Stand älter als der zuletzt bekannte ist (bleibt lesend).
    /// </summary>
    public async Task<bool> TrySwitchToWritableAsync(bool takeOverStale)
    {
        if (ReadOnlyReason == ReadOnlyReason.None)
        {
            return true;
        }

        var currentLock = WorkspaceLock.Read(WorkspacePath);
        if (currentLock is not null && currentLock.SessionId != SessionId
            && (!currentLock.IsStale(Now, _computerName) || !takeOverStale))
        {
            OtherUsage = currentLock.ToUsage(Now, _computerName);
            throw new WorkspaceInUseException(OtherUsage);
        }

        WriteOwnLock(Now);
        try
        {
            await ReloadFromCanonicalAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            WorkspaceLock.DeleteIfOwned(WorkspacePath, SessionId);
            if (_connection.State != System.Data.ConnectionState.Open)
            {
                await _connection.OpenAsync();
            }

            await MakeReadOnlyAsync(ReadOnlyReason, OtherUsage);
            throw new WorkspaceException(InfrastructureTexts.Get("Workspace.Error.Locked"), exception);
        }

        var dataVersion = await ReadDataVersionAsync(_connection);
        if (_localState.KnownDataVersion(WorkspacePath) is { } known && dataVersion < known)
        {
            WorkspaceLock.DeleteIfOwned(WorkspacePath, SessionId);
            await MakeReadOnlyAsync(ReadOnlyReason.OlderThanKnown, null);
            return false;
        }

        ReadOnlyReason = ReadOnlyReason.None;
        OtherUsage = null;
        HasConflict = false;
        _pendingWriteBack = false;
        return true;
    }

    /// <summary>
    /// Erneuert die Nutzungsmeldung. Gehört sie nicht mehr dieser Sitzung, wird die Sitzung
    /// lesend; ungespeicherte Änderungen gibt es dann nicht, weil jede sofort zurückgeschrieben wird.
    /// </summary>
    public async Task RenewAsync()
    {
        if (ReadOnlyReason != ReadOnlyReason.None || HasConflict)
        {
            return;
        }

        var currentLock = WorkspaceLock.Read(WorkspacePath);
        if (currentLock is not null && currentLock.SessionId != SessionId)
        {
            await MakeReadOnlyAsync(ReadOnlyReason.UsageLost, currentLock.ToUsage(Now, _computerName));
            StateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (currentLock is null && !string.Equals(HashFile(CanonicalPath), _expectedHash, StringComparison.Ordinal))
        {
            // Meldung weg und Datei geändert: ein anderer Computer hat zwischendurch gearbeitet.
            await MakeReadOnlyAsync(ReadOnlyReason.UsageLost, null);
            StateChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        WriteOwnLock(currentLock?.StartedUtc ?? Now);
    }

    /// <summary>
    /// Beim Schliessen: offene Rückschreibung nachholen, Meldung entfernen, Arbeitskopie
    /// löschen. Konnte nicht zurückgeschrieben werden, bleibt die Arbeitskopie als
    /// Konfliktkopie im Arbeitsbereich oder – falls auch das scheitert – lokal liegen.
    /// </summary>
    public async Task CloseAsync()
    {
        var keepWorkingCopy = false;
        if (ReadOnlyReason == ReadOnlyReason.None && (_pendingWriteBack || HasConflict))
        {
            try
            {
                if (HasConflict)
                {
                    CopyToConflictFolder(WorkingCopyPath, "lokal");
                }
                else
                {
                    await WriteBackAsync();
                }
            }
            catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException)
            {
                try
                {
                    CopyToConflictFolder(WorkingCopyPath, "lokal");
                }
                catch (Exception inner) when (inner is IOException or UnauthorizedAccessException)
                {
                    keepWorkingCopy = true;
                }
            }
        }

        if (ReadOnlyReason == ReadOnlyReason.None)
        {
            try
            {
                WorkspaceLock.DeleteIfOwned(WorkspacePath, SessionId);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Bleibt liegen und gilt nach Ablauf als veraltet.
            }
        }

        await _connection.CloseAsync();
        SqliteConnection.ClearPool(_connection);
        if (!keepWorkingCopy)
        {
            TryDelete(WorkingCopyPath);
        }
    }

    public static string HashFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    public static async Task<long> ReadDataVersionAsync(SqliteConnection connection, string schema = "main")
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT value FROM {schema}.app_metadata WHERE key = 'data_version';";
        var value = await command.ExecuteScalarAsync();
        return value is string text && long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var version) ? version : 0;
    }

    private async Task<long> IncrementDataVersionAsync()
    {
        var next = await ReadDataVersionAsync(_connection) + 1;
        await using var command = _connection.CreateCommand();
        command.CommandText = """
            INSERT INTO app_metadata(key, value) VALUES ('data_version', $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$value", next.ToString(CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
        return next;
    }

    /// <summary>Kopie über eine temporäre Datei im Arbeitsbereich, dann Umbenennen.</summary>
    private void ReplaceCanonicalWith(string sourcePath)
    {
        var temporary = Path.Combine(WorkspacePath, $".{DatabaseFileName}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.Copy(sourcePath, temporary, overwrite: false);
            var hash = HashFile(temporary);
            File.Move(temporary, CanonicalPath, overwrite: true);
            _expectedHash = hash;
        }
        finally
        {
            TryDelete(temporary);
        }
    }

    private async Task ReloadFromCanonicalAsync()
    {
        await _connection.CloseAsync();
        SqliteConnection.ClearPool(_connection);
        File.Copy(CanonicalPath, WorkingCopyPath, overwrite: true);
        _expectedHash = HashFile(WorkingCopyPath);
        await _connection.OpenAsync();
    }

    private string CopyToConflictFolder(string sourcePath, string label)
    {
        var folder = Path.Combine(WorkspacePath, ConflictFolderName);
        Directory.CreateDirectory(folder);
        var stamp = Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var target = Path.Combine(folder, $"contracttracker-{stamp}-{SafeName(_computerName)}-{label}.db");
        for (var counter = 2; File.Exists(target); counter++)
        {
            target = Path.Combine(folder, $"contracttracker-{stamp}-{SafeName(_computerName)}-{label}-{counter}.db");
        }

        File.Copy(sourcePath, target);
        return target;
    }

    private static string SafeName(string value)
    {
        var cleaned = new string(value.Select(ch => char.IsAsciiLetterOrDigit(ch) || ch == '-' ? ch : '_').ToArray());
        return cleaned.Length == 0 ? "rechner" : cleaned;
    }

    internal static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Temporäre Datei; wird beim nächsten Start bereinigt.
        }
    }
}
