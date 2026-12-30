using System.Globalization;
using ContractTracker.Application.Contracts;
using ContractTracker.Application.Workspaces;
using ContractTracker.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

internal sealed class SqlCipherWorkspaceSession : IWorkspaceSession
{
    private readonly SqliteConnection _connection;
    private readonly SqliteGate _gate;
    private readonly WorkspaceCoordinator _coordinator;
    private readonly SqliteContractRepository _contracts;
    private readonly SqliteAttachmentStore _attachments;
    private readonly WorkspaceBackupStore _backups;
    private readonly TimeProvider _timeProvider;
    private readonly LocalWorkspaceState _localState;
    private ITimer? _heartbeat;
    private bool _disposed;

    public SqlCipherWorkspaceSession(
        SqliteConnection connection,
        WorkspaceInfo info,
        WorkspaceCoordinator coordinator,
        TimeProvider timeProvider,
        string computerName,
        LocalWorkspaceState localState)
    {
        _connection = connection;
        _coordinator = coordinator;
        _timeProvider = timeProvider;
        _localState = localState;
        Info = info;
        _gate = new SqliteGate(connection)
        {
            WritableCheck = coordinator.EnsureWritable,
            AfterChangeAsync = coordinator.WriteBackAsync,
        };
        _contracts = new SqliteContractRepository(connection, _gate, timeProvider, computerName);
        _attachments = new SqliteAttachmentStore(connection, _gate, info.WorkspacePath, timeProvider, computerName);
        _backups = new WorkspaceBackupStore(connection, _gate, coordinator, timeProvider, computerName);
        coordinator.AfterWriteBackAsync = _backups.CreateDailyIfDueAsync;
        coordinator.StateChanged += (_, e) => StateChanged?.Invoke(this, e);
    }

    public WorkspaceInfo Info { get; }

    public IContractRepository Contracts => _contracts;

    public ICategoryRepository Categories => _contracts;

    public IAttachmentStore Attachments => _attachments;

    public IWorkspaceBackups Backups => _backups;

    public ReadOnlyReason ReadOnlyReason => _coordinator.ReadOnlyReason;

    public WorkspaceUsage? OtherUsage => _coordinator.OtherUsage;

    public bool HasConflict => _coordinator.HasConflict;

    public DateTimeOffset? LastSavedUtc => _coordinator.LastSavedUtc;

    public event EventHandler? StateChanged;

    /// <summary>Schliesst das Öffnen ab, lesend oder schreibbar.</summary>
    internal Task InitializeAsync(int schemaVersion, ReadOnlyReason readOnly, WorkspaceUsage? otherUsage, CancellationToken cancellationToken) =>
        _gate.RunExclusiveAsync(async () =>
        {
            if (readOnly != ReadOnlyReason.None)
            {
                // Nur für die Anzeige: Migration und Kennungen bleiben in der lokalen Kopie.
                if (schemaVersion < SchemaMigrations.CurrentVersion)
                {
                    await SchemaMigrations.MigrateAsync(_connection, schemaVersion, _timeProvider, cancellationToken);
                }

                await EnsureMetadataAsync(cancellationToken);
                await _coordinator.MakeReadOnlyAsync(readOnly, otherUsage);
                return true;
            }

            await PrepareWritableAsync(schemaVersion, cancellationToken);
            return true;
        });

    public async Task<bool> SwitchToWritableAsync(bool takeOverStale = false, CancellationToken cancellationToken = default)
    {
        var switched = await _gate.RunExclusiveAsync(async () =>
        {
            if (!await _coordinator.TrySwitchToWritableAsync(takeOverStale))
            {
                return false;
            }

            await PrepareWritableAsync(await ReadSchemaVersionAsync(cancellationToken), cancellationToken);
            return true;
        });

        StateChanged?.Invoke(this, EventArgs.Empty);
        return switched;
    }

    /// <summary>
    /// Schreibbare Sitzung vorbereiten: vor einer Migration sichern, migrieren, fehlende
    /// Kennungen ergänzen, bei Änderungen zurückschreiben und die Nutzungsmeldung pflegen.
    /// Läuft im Gate.
    /// </summary>
    private async Task PrepareWritableAsync(int schemaVersion, CancellationToken cancellationToken)
    {
        var changed = false;
        if (schemaVersion < SchemaMigrations.CurrentVersion)
        {
            await _backups.CreateFromFileAsync(_coordinator.WorkingCopyPath, BackupReason.BeforeMigration);
            await SchemaMigrations.MigrateAsync(_connection, schemaVersion, _timeProvider, cancellationToken);
            changed = true;
        }

        changed |= await EnsureMetadataAsync(cancellationToken);
        if (changed)
        {
            await _coordinator.WriteBackAsync();
        }
        else
        {
            _localState.Remember(Info.WorkspacePath, await WorkspaceCoordinator.ReadDataVersionAsync(_connection));
        }

        _heartbeat ??= _timeProvider.CreateTimer(_ => _ = RenewAsync(), null, WorkspaceLock.RenewInterval, WorkspaceLock.RenewInterval);
    }

    private async Task<int> ReadSchemaVersionAsync(CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    public Task<string> ResolveConflictAsync(ConflictChoice choice, CancellationToken cancellationToken = default) =>
        _gate.RunExclusiveAsync(() => _coordinator.ResolveConflictAsync(
            choice,
            path => _backups.CreateFromFileAsync(path, BackupReason.BeforeConflictResolution)));

    /// <summary>Für Tests: Erneuerung sofort ausführen statt auf den Zeitgeber zu warten.</summary>
    internal async Task RenewAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await _gate.RunExclusiveAsync(async () =>
            {
                await _coordinator.RenewAsync();
                return true;
            });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or WorkspaceException or ObjectDisposedException or SqliteException)
        {
            // Ordner kurz nicht erreichbar: beim nächsten Takt erneut versuchen.
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_heartbeat is not null)
        {
            await _heartbeat.DisposeAsync();
        }

        await _gate.RunExclusiveAsync(async () =>
        {
            await _coordinator.CloseAsync();
            return true;
        });
        _attachments.Dispose();
        _gate.Dispose();
        await _connection.DisposeAsync();
    }

    private async Task<bool> EnsureMetadataAsync(CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = """
            INSERT OR IGNORE INTO app_metadata(key, value) VALUES ('workspace_id', $id);
            INSERT OR IGNORE INTO app_metadata(key, value) VALUES ('data_version', '0');
            """;
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }
}
