using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

/// <summary>
/// Serialisiert alle Zugriffe auf die gemeinsame SQLite-Verbindung einer Sitzung und
/// übersetzt SQLite-Fehler in Meldungen für die Oberfläche.
/// </summary>
internal sealed class SqliteGate : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<T> RunAsync<T>(Func<Task<T>> action)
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

    public void Dispose() => _lock.Dispose();
}
