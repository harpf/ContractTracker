using ContractTracker.Infrastructure.Localization;
using System.Globalization;
using ContractTracker.Application.Workspaces;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

public sealed class SqlCipherWorkspaceDatabase : IWorkspaceDatabase
{
    private const string DatabaseFileName = WorkspaceCoordinator.DatabaseFileName;
    private const string WorkingCopyFolderName = "Arbeitskopien";
    private const int MinimumPasswordLength = 12;

    // Wartezeit bei gesperrter Datei. Der Standard von 30 Sekunden wirkt in der
    // Oberfläche wie ein Hänger; danach meldet die App die Sperre ausdrücklich.
    private const int BusyTimeoutSeconds = 5;

    // Primäre SQLite-Fehlercodes, siehe https://sqlite.org/rescode.html
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteReadOnly = 8;
    private const int SqliteCantOpen = 14;
    private const int SqliteNotADatabase = 26;

    private static readonly object InitializationLock = new();
    private static bool _initialized;

    private readonly TimeProvider _timeProvider;
    private readonly string _computerName;
    private readonly string _workingCopyRoot;
    private readonly LocalWorkspaceState _localState;

    public SqlCipherWorkspaceDatabase()
        : this(TimeProvider.System, Environment.MachineName)
    {
    }

    /// <param name="localDataRoot">
    /// Lokaler, nicht synchronisierter Ordner für Arbeitskopien und den zuletzt bekannten
    /// Datenstand; Standard ist <c>%LocalAppData%\ContractTracker</c>.
    /// </param>
    public SqlCipherWorkspaceDatabase(TimeProvider timeProvider, string computerName, string? localDataRoot = null)
    {
        _timeProvider = timeProvider;
        _computerName = computerName;
        var root = localDataRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ContractTracker");
        _workingCopyRoot = Path.Combine(root, WorkingCopyFolderName);
        _localState = new LocalWorkspaceState(root);
    }

    public async Task<IWorkspaceSession> CreateAsync(
        string workspacePath,
        string password,
        CancellationToken cancellationToken = default)
    {
        var databasePath = GetDatabasePath(workspacePath);
        ValidateNewPassword(password);
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

        if (File.Exists(databasePath))
        {
            throw new IOException(InfrastructureTexts.Get("Workspace.Error.AlreadyExists"));
        }

        var temporaryPath = Path.Combine(
            Path.GetDirectoryName(databasePath)!,
            $".{DatabaseFileName}.{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var connection = CreateConnection(temporaryPath, password))
            {
                await connection.OpenAsync(cancellationToken);
                await ReadCipherVersionAsync(connection, cancellationToken);
                await SchemaMigrations.MigrateAsync(connection, 0, _timeProvider, cancellationToken);
                await connection.CloseAsync();
            }

            File.Move(temporaryPath, databasePath, overwrite: false);
        }
        catch (SqliteException exception)
        {
            throw MapSqliteException(exception);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }

        return await OpenSessionAsync(workspacePath, password, WorkspaceOpenMode.Normal, cancellationToken);
    }

    public async Task<IWorkspaceSession> OpenAsync(
        string workspacePath,
        string password,
        WorkspaceOpenMode mode = WorkspaceOpenMode.Normal,
        CancellationToken cancellationToken = default)
    {
        var databasePath = GetDatabasePath(workspacePath);
        ValidatePasswordPresent(password);

        if (!File.Exists(databasePath))
        {
            throw new FileNotFoundException(InfrastructureTexts.Get("Workspace.Error.NotFound"), databasePath);
        }

        return await OpenSessionAsync(workspacePath, password, mode, cancellationToken);
    }

    /// <summary>
    /// Entfernt Arbeitskopien, die nach einem Absturz liegen geblieben sind. Sie sind
    /// verschlüsselt; gelöscht wird erst nach sieben Tagen, damit eine laufende zweite
    /// Instanz nie ihre Kopie verliert.
    /// </summary>
    public void CleanupStaleWorkingCopies()
    {
        if (!Directory.Exists(_workingCopyRoot))
        {
            return;
        }

        var limit = _timeProvider.GetUtcNow().UtcDateTime - TimeSpan.FromDays(7);
        foreach (var file in Directory.EnumerateFiles(_workingCopyRoot, "*.db"))
        {
            if (File.GetLastWriteTimeUtc(file) < limit)
            {
                WorkspaceCoordinator.TryDelete(file);
            }
        }
    }

    /// <summary>
    /// Entfernt entschlüsselte Ansichtskopien von Anhängen, die nach einem Absturz oder
    /// bei noch geöffneter Datei liegengeblieben sind. Beim Programmstart aufrufen.
    /// </summary>
    public static void CleanupTemporaryFiles() => Contracts.SqliteAttachmentStore.CleanupViewingRoot();

    /// <summary>Direkte Verbindung zur kanonischen Datei; nur für Tests und Diagnose.</summary>
    internal static SqliteConnection OpenConnection(string workspacePath, string password) =>
        CreateConnection(GetDatabasePath(workspacePath), password);

    private async Task<IWorkspaceSession> OpenSessionAsync(
        string workspacePath,
        string password,
        WorkspaceOpenMode mode,
        CancellationToken cancellationToken)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspacePath));
        var canonicalPath = GetDatabasePath(fullPath);
        var now = _timeProvider.GetUtcNow();
        var sessionId = Guid.NewGuid();

        // 1. Nutzungsmeldung: eine fremde Meldung verhindert das normale Öffnen.
        var existing = WorkspaceLock.Read(fullPath);
        var readOnly = mode == WorkspaceOpenMode.ReadOnly ? ReadOnlyReason.InUseElsewhere : ReadOnlyReason.None;
        if (readOnly == ReadOnlyReason.None && existing is not null
            && (mode == WorkspaceOpenMode.Normal || !existing.IsStale(now, _computerName)))
        {
            throw new WorkspaceInUseException(existing.ToUsage(now, _computerName));
        }

        var lockWritten = false;
        if (readOnly == ReadOnlyReason.None)
        {
            new WorkspaceLock(_computerName, sessionId, now, now, Environment.ProcessId).Write(fullPath);
            lockWritten = true;
        }

        // 2. Lokale Arbeitskopie; die kanonische Datei wird nie direkt geöffnet.
        Directory.CreateDirectory(_workingCopyRoot);
        var workingCopy = Path.Combine(_workingCopyRoot, sessionId.ToString("N") + ".db");
        string expectedHash;
        try
        {
            File.Copy(canonicalPath, workingCopy);
            expectedHash = WorkspaceCoordinator.HashFile(workingCopy);
        }
        catch (IOException exception)
        {
            // Unter Windows z. B., wenn eine ältere App-Version die Datei noch exklusiv offen hält.
            WorkspaceCoordinator.TryDelete(workingCopy);
            if (lockWritten)
            {
                WorkspaceLock.DeleteIfOwned(fullPath, sessionId);
            }

            throw new WorkspaceException(InfrastructureTexts.Get("Workspace.Error.Locked"), exception);
        }

        var connection = CreateConnection(workingCopy, password);
        try
        {
            await connection.OpenAsync(cancellationToken);
            var cipherVersion = await ReadCipherVersionAsync(connection, cancellationToken);
            var schemaVersion = await ReadSchemaVersionAsync(connection, cancellationToken);

            if (schemaVersion < 1 || schemaVersion > SchemaMigrations.CurrentVersion)
            {
                throw new WorkspaceException(schemaVersion < 1
                    ? InfrastructureTexts.Get("Workspace.Error.NotAWorkspace")
                    : InfrastructureTexts.Format("Workspace.Error.NewerSchema", schemaVersion, SchemaMigrations.CurrentVersion));
            }

            // 3. Integrität der Kopie.
            await using (var check = connection.CreateCommand())
            {
                check.CommandText = "PRAGMA quick_check;";
                if (!string.Equals(Convert.ToString(await check.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture), "ok", StringComparison.Ordinal))
                {
                    throw new WorkspaceException(InfrastructureTexts.Get("Workspace.Error.Integrity"));
                }
            }

            // 4. Älter als der zuletzt hier bekannte Stand: vermutlich noch nicht fertig synchronisiert.
            var dataVersion = await WorkspaceCoordinator.ReadDataVersionAsync(connection);
            if (readOnly == ReadOnlyReason.None && _localState.KnownDataVersion(fullPath) is { } known && dataVersion < known)
            {
                readOnly = ReadOnlyReason.OlderThanKnown;
                WorkspaceLock.DeleteIfOwned(fullPath, sessionId);
                lockWritten = false;
            }

            var info = new WorkspaceInfo(fullPath, SchemaMigrations.CurrentVersion, $"SQLCipher {cipherVersion}");
            var coordinator = new WorkspaceCoordinator(
                connection, fullPath, workingCopy, expectedHash, sessionId, _timeProvider, _computerName, _localState);
            var session = new SqlCipherWorkspaceSession(connection, info, coordinator, _timeProvider, _computerName, _localState);
            await session.InitializeAsync(schemaVersion, readOnly, readOnly == ReadOnlyReason.InUseElsewhere ? existing?.ToUsage(now, _computerName) : null, cancellationToken);
            return session;
        }
        catch (Exception exception)
        {
            await connection.DisposeAsync();
            SqliteConnection.ClearPool(connection);
            WorkspaceCoordinator.TryDelete(workingCopy);
            if (lockWritten)
            {
                WorkspaceLock.DeleteIfOwned(fullPath, sessionId);
            }

            if (exception is SqliteException sqlite)
            {
                throw MapSqliteException(sqlite);
            }

            throw;
        }
    }

    /// <summary>
    /// Übersetzt SQLite-Fehler in Meldungen für die Oberfläche. Nur „keine gültige
    /// Datenbank" bedeutet falsches Passwort; eine gesperrte Datei auf einem Sync-Ordner
    /// oder einer NAS-Freigabe darf nicht als Passwortfehler erscheinen.
    /// </summary>
    internal static WorkspaceException MapSqliteException(SqliteException exception) =>
        exception.SqliteErrorCode switch
        {
            SqliteNotADatabase => new WorkspaceAuthenticationException(exception),
            SqliteReadOnly => new WorkspaceReadOnlyException(),
            SqliteBusy or SqliteLocked => new WorkspaceException(
                InfrastructureTexts.Get("Workspace.Error.Locked"),
                exception),
            SqliteCantOpen => new WorkspaceException(
                InfrastructureTexts.Get("Workspace.Error.CannotOpen"),
                exception),
            _ => new WorkspaceException(
                InfrastructureTexts.Format("Workspace.Error.Sqlite", exception.SqliteErrorCode),
                exception),
        };

    private static SqliteConnection CreateConnection(string databasePath, string password)
    {
        EnsureSqlCipherInitialized();
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Password = password,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = BusyTimeoutSeconds,
        };

        return new SqliteConnection(builder.ConnectionString);
    }

    private static async Task<int> ReadSchemaVersionAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    private static async Task<string> ReadCipherVersionAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA cipher_version;";
        var version = Convert.ToString(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(version))
        {
            throw new WorkspaceException(InfrastructureTexts.Get("Workspace.Error.NoSqlCipher"));
        }

        return version;
    }

    private static string GetDatabasePath(string workspacePath)
    {
        if (string.IsNullOrWhiteSpace(workspacePath))
        {
            throw new ArgumentException(InfrastructureTexts.Get("Workspace.Error.PathRequired"), nameof(workspacePath));
        }

        return Path.Combine(Path.GetFullPath(workspacePath), DatabaseFileName);
    }

    // Die Mindestlänge gilt nur beim Erstellen. Beim Öffnen entscheidet allein SQLCipher,
    // damit eine spätere Änderung der Regel bestehende Arbeitsbereiche nicht aussperrt.
    private static void ValidateNewPassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinimumPasswordLength)
        {
            throw new ArgumentException(
                InfrastructureTexts.Format("Workspace.Error.PasswordTooShort", MinimumPasswordLength),
                nameof(password));
        }
    }

    private static void ValidatePasswordPresent(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException(InfrastructureTexts.Get("Workspace.Error.PasswordRequired"), nameof(password));
        }
    }

    private static void EnsureSqlCipherInitialized()
    {
        if (_initialized)
        {
            return;
        }

        lock (InitializationLock)
        {
            if (_initialized)
            {
                return;
            }

            SQLitePCL.Batteries_V2.Init();
            _initialized = true;
        }
    }
}
