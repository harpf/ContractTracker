using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

/// <summary>
/// Serialisiert alle Zugriffe auf die gemeinsame SQLite-Verbindung einer Sitzung und
/// übersetzt SQLite-Fehler in Meldungen für die Oberfläche. Hat ein Zugriff die Datenbank
/// geändert (<c>total_changes()</c>), wird danach <see cref="AfterChangeAsync"/> ausgeführt –
/// so erreicht jede Änderung den Arbeitsbereich, auch eine versteckte wie das erstmalige
/// Anlegen des Anhangschlüssels.
/// </summary>
internal sealed class SqliteGate : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly SqliteConnection? _connection;

    public SqliteGate(SqliteConnection? connection = null)
    {
        _connection = connection;
    }

    public Func<Task>? AfterChangeAsync { get; set; }

    /// <summary>Wirft, wenn die Sitzung nicht schreiben darf (lesend oder Konflikt offen).</summary>
    public Action? WritableCheck { get; set; }

    public void EnsureWritable() => WritableCheck?.Invoke();

    public async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        await _lock.WaitAsync();
        try
        {
            var before = await TotalChangesAsync();
            var result = await action();
            if (AfterChangeAsync is { } after && await TotalChangesAsync() != before)
            {
                await after();
            }

            return result;
        }
        catch (SqliteException exception)
        {
            throw SqlCipherWorkspaceDatabase.MapSqliteException(exception);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Exklusiv, aber ohne Rückschreiben (Sicherungen, Nutzungsmeldung, Konfliktlösung).</summary>
    public async Task<T> RunExclusiveAsync<T>(Func<Task<T>> action)
    {
        await _lock.WaitAsync();
        try
        {
            return await action();
        }
        catch (SqliteException exception)
        {
            throw SqlCipherWorkspaceDatabase.MapSqliteException(exception);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<long> TotalChangesAsync()
    {
        if (_connection is null || AfterChangeAsync is null)
        {
            return 0;
        }

        await using var command = _connection.CreateCommand();
        command.CommandText = "SELECT total_changes();";
        return Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    public void Dispose() => _lock.Dispose();
}
