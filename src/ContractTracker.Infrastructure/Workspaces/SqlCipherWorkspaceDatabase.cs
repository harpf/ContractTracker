using System.Globalization;
using ContractTracker.Application.Workspaces;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

public sealed class SqlCipherWorkspaceDatabase : IWorkspaceDatabase
{
    private const string DatabaseFileName = "contracttracker.db";
    private const int MinimumPasswordLength = 12;

    // Wartezeit bei gesperrter Datei. Der Standard von 30 Sekunden wirkt in der
    // Oberfläche wie ein Hänger; danach meldet die App die Sperre ausdrücklich.
    private const int BusyTimeoutSeconds = 5;

    // Primäre SQLite-Fehlercodes, siehe https://sqlite.org/rescode.html
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteCantOpen = 14;
    private const int SqliteNotADatabase = 26;

    private static readonly object InitializationLock = new();
    private static bool _initialized;

    private readonly TimeProvider _timeProvider;
    private readonly string _computerName;

    public SqlCipherWorkspaceDatabase()
        : this(TimeProvider.System, Environment.MachineName)
    {
    }

    public SqlCipherWorkspaceDatabase(TimeProvider timeProvider, string computerName)
    {
        _timeProvider = timeProvider;
        _computerName = computerName;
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
            throw new IOException("Im gewählten Arbeitsbereich ist bereits eine Datenbank vorhanden.");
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

        return await OpenSessionAsync(workspacePath, password, cancellationToken);
    }

    public async Task<IWorkspaceSession> OpenAsync(
        string workspacePath,
        string password,
        CancellationToken cancellationToken = default)
    {
        var databasePath = GetDatabasePath(workspacePath);
        ValidatePasswordPresent(password);

        if (!File.Exists(databasePath))
        {
            throw new FileNotFoundException("Im gewählten Arbeitsbereich wurde keine Datenbank gefunden.", databasePath);
        }

        return await OpenSessionAsync(workspacePath, password, cancellationToken);
    }

    /// <summary>
    /// Entfernt entschlüsselte Ansichtskopien von Anhängen, die nach einem Absturz oder
    /// bei noch geöffneter Datei liegengeblieben sind. Beim Programmstart aufrufen.
    /// </summary>
    public static void CleanupTemporaryFiles() => Contracts.SqliteAttachmentStore.CleanupViewingRoot();

    internal static SqliteConnection OpenConnection(string workspacePath, string password) =>
        CreateConnection(GetDatabasePath(workspacePath), password);

    private async Task<IWorkspaceSession> OpenSessionAsync(
        string workspacePath,
        string password,
        CancellationToken cancellationToken)
    {
        var connection = OpenConnection(workspacePath, password);
        try
        {
            await connection.OpenAsync(cancellationToken);
            var cipherVersion = await ReadCipherVersionAsync(connection, cancellationToken);
            var schemaVersion = await ReadSchemaVersionAsync(connection, cancellationToken);

            if (schemaVersion < 1 || schemaVersion > SchemaMigrations.CurrentVersion)
            {
                throw new WorkspaceException(schemaVersion < 1
                    ? "Die Datei ist kein ContractTracker-Arbeitsbereich."
                    : $"Der Arbeitsbereich hat die Schema-Version {schemaVersion}; diese App-Version unterstützt höchstens Version {SchemaMigrations.CurrentVersion}. Bitte die App aktualisieren.");
            }

            await SchemaMigrations.MigrateAsync(connection, schemaVersion, _timeProvider, cancellationToken);

            var info = new WorkspaceInfo(
                Path.GetFullPath(workspacePath),
                SchemaMigrations.CurrentVersion,
                $"SQLCipher {cipherVersion}");

            return new SqlCipherWorkspaceSession(connection, info, _timeProvider, _computerName);
        }
        catch (SqliteException exception)
        {
            await connection.DisposeAsync();
            throw MapSqliteException(exception);
        }
        catch
        {
            await connection.DisposeAsync();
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
            SqliteBusy or SqliteLocked => new WorkspaceException(
                "Der Arbeitsbereich ist gerade gesperrt, etwa durch ein anderes Programm oder eine laufende Synchronisation. Bitte später erneut versuchen.",
                exception),
            SqliteCantOpen => new WorkspaceException(
                "Die Datenbankdatei konnte nicht geöffnet werden. Bitte Pfad, Berechtigungen und Erreichbarkeit des Speicherorts prüfen.",
                exception),
            _ => new WorkspaceException(
                $"Zugriff auf den Arbeitsbereich fehlgeschlagen (SQLite-Fehler {exception.SqliteErrorCode}).",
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
            throw new WorkspaceException("Die geladene SQLite-Bibliothek unterstützt SQLCipher nicht.");
        }

        return version;
    }

    private static string GetDatabasePath(string workspacePath)
    {
        if (string.IsNullOrWhiteSpace(workspacePath))
        {
            throw new ArgumentException("Arbeitsbereichspfad ist erforderlich.", nameof(workspacePath));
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
                $"Das Arbeitsbereich-Passwort muss mindestens {MinimumPasswordLength} Zeichen enthalten.",
                nameof(password));
        }
    }

    private static void ValidatePasswordPresent(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Bitte das Arbeitsbereich-Passwort eingeben.", nameof(password));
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
