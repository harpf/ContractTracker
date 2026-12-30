using ContractTracker.Application.Workspaces;
using ContractTracker.Domain.Contracts;
using ContractTracker.Infrastructure.Workspaces;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Tests.Workspaces;

public sealed class SqlCipherWorkspaceDatabaseTests : IDisposable
{
    private const string Password = "correct horse battery staple";

    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "ContractTracker.Tests",
        Guid.NewGuid().ToString("N"));

    private string DatabasePath => Path.Combine(_directory, "contracttracker.db");

    [Fact]
    public async Task CreateAndOpen_UsesSqlCipherAndCurrentSchemaVersion()
    {
        var database = new SqlCipherWorkspaceDatabase();

        await using (var created = await database.CreateAsync(_directory, Password))
        {
            Assert.Equal(5, created.Info.SchemaVersion);
        }

        await using var opened = await database.OpenAsync(_directory, Password);
        Assert.Equal(5, opened.Info.SchemaVersion);
        Assert.Contains("SQLCipher", opened.Info.EncryptionProvider, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Open_WithWrongPassword_IsRejected()
    {
        var database = new SqlCipherWorkspaceDatabase();
        await (await database.CreateAsync(_directory, Password)).DisposeAsync();

        await Assert.ThrowsAsync<WorkspaceAuthenticationException>(() =>
            database.OpenAsync(_directory, "wrong password"));
    }

    [Fact]
    public async Task DatabaseFile_DoesNotContainContractPlaintext()
    {
        const string marker = "ERFUNDENER-KLARTEXT-MARKER-9f62d";
        var database = new SqlCipherWorkspaceDatabase();
        await using (var session = await database.CreateAsync(_directory, Password))
        {
            await session.Contracts.SaveAsync(Contract.CreateNew($"{marker} Partner", $"{marker} Vertrag") with
            {
                Notes = marker,
                PaymentNote = marker,
                Card = new PaymentCard("Erfundene Karte", $"{marker} Inhaber", "4242", 8, 2028),
                WarrantyEntries = [WarrantyEntry.Create(new DateOnly(2026, 12, 1), $"{marker} Garantiefall")],
            });
        }

        var bytes = await File.ReadAllBytesAsync(DatabasePath);
        var fileContent = System.Text.Encoding.UTF8.GetString(bytes);

        Assert.DoesNotContain(marker, fileContent, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite format 3", fileContent, StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Open_PlainSqliteDatabase_IsRejected()
    {
        Directory.CreateDirectory(_directory);
        await using (var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE plaintext(value TEXT);";
            await command.ExecuteNonQueryAsync();
        }

        var database = new SqlCipherWorkspaceDatabase();

        await Assert.ThrowsAsync<WorkspaceAuthenticationException>(() =>
            database.OpenAsync(_directory, Password));
    }

    [Fact]
    public async Task Create_WithShortPassword_IsRejected()
    {
        var database = new SqlCipherWorkspaceDatabase();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            database.CreateAsync(_directory, "zu-kurz"));
        Assert.False(File.Exists(DatabasePath));
    }

    [Fact]
    public async Task Open_WithShortWrongPassword_ReportsAuthenticationFailure()
    {
        // Die Mindestlänge gilt nur beim Erstellen; beim Öffnen entscheidet SQLCipher.
        var database = new SqlCipherWorkspaceDatabase();
        await (await database.CreateAsync(_directory, Password)).DisposeAsync();

        await Assert.ThrowsAsync<WorkspaceAuthenticationException>(() =>
            database.OpenAsync(_directory, "kurz"));
    }

    [Fact]
    public async Task Create_WhenDatabaseExists_IsRejectedAndKeepsExistingFile()
    {
        var database = new SqlCipherWorkspaceDatabase();
        await (await database.CreateAsync(_directory, Password)).DisposeAsync();
        var before = await File.ReadAllBytesAsync(DatabasePath);

        await Assert.ThrowsAsync<IOException>(() =>
            database.CreateAsync(_directory, "another strong password"));

        Assert.Equal(before, await File.ReadAllBytesAsync(DatabasePath));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Open_WithNewerSchemaVersion_IsRejectedWithoutAuthenticationError()
    {
        var database = new SqlCipherWorkspaceDatabase();
        await (await database.CreateAsync(_directory, Password)).DisposeAsync();
        await ExecuteAsync("PRAGMA user_version = 99;");

        var exception = await Assert.ThrowsAsync<WorkspaceException>(() =>
            database.OpenAsync(_directory, Password));

        Assert.IsNotType<WorkspaceAuthenticationException>(exception);
        Assert.Contains("99", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Open_SchemaVersionOne_IsMigratedAndKeepsMetadata()
    {
        // Arbeitsbereich im Zustand der ersten Version nachbauen.
        Directory.CreateDirectory(_directory);
        await ExecuteAsync("""
            CREATE TABLE app_metadata (key TEXT PRIMARY KEY NOT NULL, value TEXT NOT NULL);
            INSERT INTO app_metadata(key, value) VALUES ('created_utc', '2026-12-07T00:00:00.0000000+00:00');
            PRAGMA user_version = 1;
            """);

        var database = new SqlCipherWorkspaceDatabase();
        await using (var session = await database.OpenAsync(_directory, Password))
        {
            Assert.Equal(5, session.Info.SchemaVersion);
            await session.Contracts.SaveAsync(Contract.CreateNew("Erfundener Partner AG", "Erfundener Vertrag"));
            Assert.Single(await session.Contracts.ListAsync());
        }

        Assert.Equal("5", await ScalarAsync("PRAGMA user_version;"));
        Assert.Equal("2026-12-07T00:00:00.0000000+00:00", await ScalarAsync("SELECT value FROM app_metadata WHERE key = 'created_utc';"));
    }

    [Fact]
    public async Task Open_WhenDatabaseIsLocked_ReportsLockNotPassword()
    {
        var database = new SqlCipherWorkspaceDatabase();
        await (await database.CreateAsync(_directory, Password)).DisposeAsync();

        await using var locker = SqlCipherWorkspaceDatabase.OpenConnection(_directory, Password);
        await locker.OpenAsync();
        await using (var command = locker.CreateCommand())
        {
            command.CommandText = "PRAGMA locking_mode = EXCLUSIVE; BEGIN EXCLUSIVE;";
            await command.ExecuteNonQueryAsync();
        }

        var exception = await Assert.ThrowsAsync<WorkspaceException>(() =>
            database.OpenAsync(_directory, Password));

        Assert.IsNotType<WorkspaceAuthenticationException>(exception);
        Assert.Contains("gesperrt", exception.Message, StringComparison.Ordinal);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = SqlCipherWorkspaceDatabase.OpenConnection(_directory, Password);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private async Task<string?> ScalarAsync(string sql)
    {
        await using var connection = SqlCipherWorkspaceDatabase.OpenConnection(_directory, Password);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
