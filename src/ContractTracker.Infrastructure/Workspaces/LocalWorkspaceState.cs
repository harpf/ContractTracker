using System.Text.Json;

namespace ContractTracker.Infrastructure.Workspaces;

/// <summary>
/// Pro Computer: zuletzt bekannte Datenversion je Arbeitsbereichspfad. Ist der Stand im
/// Arbeitsbereich älter, wurde vermutlich noch nicht fertig synchronisiert (PRD 7.2).
/// Enthält nur Pfade und Zahlen, keine fachlichen Inhalte.
/// </summary>
internal sealed class LocalWorkspaceState
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly object FileLock = new();

    private readonly string _path;

    public LocalWorkspaceState(string localDataRoot)
    {
        _path = Path.Combine(localDataRoot, "arbeitsbereiche.json");
    }

    public long? KnownDataVersion(string workspacePath)
    {
        lock (FileLock)
        {
            return Load().TryGetValue(Key(workspacePath), out var version) ? version : null;
        }
    }

    public void Remember(string workspacePath, long dataVersion)
    {
        lock (FileLock)
        {
            var entries = Load();
            entries[Key(workspacePath)] = dataVersion;
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temporary = _path + $".{Guid.NewGuid():N}.tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(entries, JsonOptions));
            File.Move(temporary, _path, overwrite: true);
        }
    }

    private Dictionary<string, long> Load()
    {
        if (!File.Exists(_path))
        {
            return new(StringComparer.Ordinal);
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, long>>(File.ReadAllText(_path), JsonOptions)
                ?? new(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new(StringComparer.Ordinal);
        }
    }

    private static string Key(string workspacePath) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(workspacePath));
}
