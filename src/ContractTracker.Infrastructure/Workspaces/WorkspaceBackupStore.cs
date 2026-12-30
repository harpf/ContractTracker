using System.Globalization;
using System.Text.Json;
using ContractTracker.Application.Workspaces;
using ContractTracker.Infrastructure.Contracts;
using ContractTracker.Infrastructure.Localization;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

/// <summary>
/// Sicherungen nach docs/03-betrieb.md: verschlüsselte Dateikopie, die entschlüsselt
/// (per ATTACH mit dem Schlüssel der offenen Sitzung) gelesen und geprüft wird, bevor sie
/// zählt. Alte Sicherungen werden erst nach einer neuen, geprüften Sicherung bereinigt.
/// Der zusätzliche Ort erhält dieselben Sicherungen und eine fortlaufende Kopie der
/// (verschlüsselten, unveränderlichen) Anhänge.
/// </summary>
internal sealed class WorkspaceBackupStore : IWorkspaceBackups
{
    public const string FolderName = "Sicherungen";
    private const string AdditionalRootName = "ContractTracker";
    private const string ManifestExtension = ".json";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly SqliteConnection _connection;
    private readonly SqliteGate _gate;
    private readonly WorkspaceCoordinator _coordinator;
    private readonly TimeProvider _timeProvider;
    private readonly string _computerName;

    public WorkspaceBackupStore(
        SqliteConnection connection,
        SqliteGate gate,
        WorkspaceCoordinator coordinator,
        TimeProvider timeProvider,
        string computerName)
    {
        _connection = connection;
        _gate = gate;
        _coordinator = coordinator;
        _timeProvider = timeProvider;
        _computerName = computerName;
    }

    public string? AdditionalLocation { get; set; }

    public AdditionalLocationStatus AdditionalStatus { get; private set; } = new(null, null);

    public string? LastAutomaticError { get; private set; }

    private string WorkspaceFolder => Path.Combine(_coordinator.WorkspacePath, FolderName);

    private DateTimeOffset Now => _timeProvider.GetUtcNow();

    public Task<BackupRetention> GetRetentionAsync(CancellationToken cancellationToken = default) =>
        _gate.RunExclusiveAsync(() => ReadRetentionAsync(cancellationToken));

    public Task SaveRetentionAsync(BackupRetention retention, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(retention);
        if (!retention.IsValid)
        {
            throw new ArgumentOutOfRangeException(nameof(retention));
        }

        _coordinator.EnsureWritable();
        return _gate.RunAsync(async () =>
        {
            await SetMetadataAsync("backup_keep_count", retention.KeepCount, cancellationToken);
            await SetMetadataAsync("backup_keep_days", retention.KeepDays, cancellationToken);
            return true;
        });
    }

    public Task<IReadOnlyList<BackupInfo>> ListAsync(CancellationToken cancellationToken = default) =>
        _gate.RunExclusiveAsync(async () =>
        {
            var additional = await AdditionalBackupFolderAsync(cancellationToken);
            IReadOnlyList<BackupInfo> result = ReadManifests(WorkspaceFolder, isAdditional: false)
                .Concat(additional is null ? [] : ReadManifests(additional, isAdditional: true))
                .OrderByDescending(backup => backup.CreatedUtc)
                .ToArray();
            return result;
        });

    public Task<BackupInfo> CreateAsync(BackupReason reason, CancellationToken cancellationToken = default)
    {
        _coordinator.EnsureWritable();
        return _gate.RunExclusiveAsync(() => CreateCoreAsync(_coordinator.WorkingCopyPath, reason, cancellationToken));
    }

    /// <summary>Höchstens eine automatische Sicherung pro Tag; läuft bereits im Gate.</summary>
    internal async Task CreateDailyIfDueAsync()
    {
        var today = DateOnly.FromDateTime(Now.ToLocalTime().DateTime);
        var latest = ReadManifests(WorkspaceFolder, isAdditional: false).MaxBy(backup => backup.CreatedUtc);
        if (latest is not null && DateOnly.FromDateTime(latest.CreatedUtc.ToLocalTime().DateTime) >= today)
        {
            return;
        }

        try
        {
            await CreateCoreAsync(_coordinator.WorkingCopyPath, BackupReason.Daily, CancellationToken.None);
            LastAutomaticError = null;
        }
        catch (Exception exception) when (exception is WorkspaceException or IOException or UnauthorizedAccessException or SqliteException)
        {
            // Speichern ist gelungen; nur die Sicherung nicht. Sichtbar machen, nicht abbrechen.
            LastAutomaticError = exception.Message;
        }
    }

    /// <summary>Sichert eine bestimmte Datei (Stand vor Migration oder Konfliktentscheidung); läuft im Gate.</summary>
    internal Task<BackupInfo> CreateFromFileAsync(string sourcePath, BackupReason reason) =>
        CreateCoreAsync(sourcePath, reason, CancellationToken.None);

    public async Task<RestoreResult> RestoreAsync(BackupInfo backup, string targetFolder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(backup);
        _coordinator.EnsureWritable();
        if (string.IsNullOrWhiteSpace(targetFolder))
        {
            throw new ArgumentException(InfrastructureTexts.Get("Workspace.Error.PathRequired"), nameof(targetFolder));
        }

        var target = Path.GetFullPath(targetFolder);
        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
        {
            throw new WorkspaceException(InfrastructureTexts.Get("Backup.Error.TargetNotEmpty"));
        }

        if (!File.Exists(backup.Path) || !string.Equals(WorkspaceCoordinator.HashFile(backup.Path), backup.Sha256, StringComparison.Ordinal))
        {
            throw new WorkspaceException(InfrastructureTexts.Get("Backup.Error.Checksum"));
        }

        return await _gate.RunExclusiveAsync(async () =>
        {
            Directory.CreateDirectory(target);
            var database = Path.Combine(target, WorkspaceCoordinator.DatabaseFileName);
            File.Copy(backup.Path, database);

            var attachmentIds = new List<Guid>();
            int contracts;
            await AttachAsync(database, cancellationToken);
            try
            {
                await VerifyAttachedAsync(cancellationToken);
                contracts = await CountAsync("contracts", cancellationToken);
                await using (var command = _connection.CreateCommand())
                {
                    command.CommandText = "SELECT id FROM pruefung.attachments;";
                    await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        attachmentIds.Add(Guid.Parse(reader.GetString(0)));
                    }
                }

                // Eigene Kennung, damit sich Original und Wiederherstellung am zusätzlichen Ort nicht vermischen.
                await using (var command = _connection.CreateCommand())
                {
                    command.CommandText = """
                        INSERT INTO pruefung.app_metadata(key, value) VALUES ('workspace_id', $id)
                        ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                        """;
                    command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
                    await command.ExecuteNonQueryAsync(cancellationToken);
                }
            }
            finally
            {
                await DetachAsync();
            }

            // Anhänge liegen neben dem Ordner „Sicherungen" – im Arbeitsbereich wie am zusätzlichen Ort.
            var sourceAttachments = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(backup.Path)!)!, SqliteAttachmentStore.FolderName);
            var targetAttachments = Path.Combine(target, SqliteAttachmentStore.FolderName);
            var copied = 0;
            var missing = 0;
            foreach (var id in attachmentIds)
            {
                var name = id.ToString("N") + SqliteAttachmentStore.StoredFileExtension;
                var source = Path.Combine(sourceAttachments, name);
                if (File.Exists(source))
                {
                    Directory.CreateDirectory(targetAttachments);
                    File.Copy(source, Path.Combine(targetAttachments, name));
                    copied++;
                }
                else
                {
                    missing++;
                }
            }

            return new RestoreResult(target, contracts, copied, missing);
        });
    }

    private async Task<BackupInfo> CreateCoreAsync(string sourcePath, BackupReason reason, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(WorkspaceFolder);
        var created = Now;
        var baseName = $"contracttracker-{created.ToLocalTime().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{ReasonName(reason)}";
        var finalPath = UniquePath(WorkspaceFolder, baseName);
        var temporary = Path.Combine(WorkspaceFolder, $".{Path.GetFileName(finalPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            File.Copy(sourcePath, temporary);
            int schemaVersion;
            long dataVersion;
            await AttachAsync(temporary, cancellationToken);
            try
            {
                schemaVersion = await VerifyAttachedAsync(cancellationToken);
                dataVersion = await WorkspaceCoordinator.ReadDataVersionAsync(_connection, "pruefung");
            }
            finally
            {
                await DetachAsync();
            }

            var hash = WorkspaceCoordinator.HashFile(temporary);
            File.Move(temporary, finalPath);
            var info = new BackupInfo(finalPath, created, reason, schemaVersion, dataVersion, hash,
                new FileInfo(finalPath).Length, _computerName, IsAdditionalLocation: false);
            WriteManifest(info);

            var retention = await ReadRetentionAsync(cancellationToken);
            Cleanup(WorkspaceFolder, retention);
            await CopyToAdditionalLocationAsync(info, retention, cancellationToken);
            return info;
        }
        finally
        {
            WorkspaceCoordinator.TryDelete(temporary);
        }
    }

    /// <summary>Fehler am zusätzlichen Ort brechen nichts ab; sie werden im Status angezeigt.</summary>
    private async Task CopyToAdditionalLocationAsync(BackupInfo info, BackupRetention retention, CancellationToken cancellationToken)
    {
        var folder = await AdditionalBackupFolderAsync(cancellationToken);
        if (folder is null)
        {
            return;
        }

        try
        {
            if (!Directory.Exists(AdditionalLocation))
            {
                throw new DirectoryNotFoundException(AdditionalLocation);
            }

            Directory.CreateDirectory(folder);
            var target = Path.Combine(folder, Path.GetFileName(info.Path));
            var temporary = target + ".tmp";
            File.Copy(info.Path, temporary, overwrite: true);
            if (!string.Equals(WorkspaceCoordinator.HashFile(temporary), info.Sha256, StringComparison.Ordinal))
            {
                File.Delete(temporary);
                throw new IOException(InfrastructureTexts.Get("Backup.Error.Checksum"));
            }

            File.Move(temporary, target, overwrite: true);
            WriteManifest(info with { Path = target, IsAdditionalLocation = true });
            MirrorAttachments(Path.Combine(Path.GetDirectoryName(folder)!, SqliteAttachmentStore.FolderName));
            Cleanup(folder, retention);
            AdditionalStatus = new AdditionalLocationStatus(Now, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            AdditionalStatus = AdditionalStatus with
            {
                LastError = InfrastructureTexts.Format("Backup.Error.Additional", exception.Message),
            };
        }
    }

    /// <summary>Kopiert nur neue Anhänge; gelöschte bleiben, weil ältere Sicherungen sie brauchen.</summary>
    private void MirrorAttachments(string targetFolder)
    {
        var source = Path.Combine(_coordinator.WorkspacePath, SqliteAttachmentStore.FolderName);
        if (!Directory.Exists(source))
        {
            return;
        }

        Directory.CreateDirectory(targetFolder);
        foreach (var file in Directory.EnumerateFiles(source, "*" + SqliteAttachmentStore.StoredFileExtension))
        {
            var target = Path.Combine(targetFolder, Path.GetFileName(file));
            if (File.Exists(target) && new FileInfo(target).Length == new FileInfo(file).Length)
            {
                continue;
            }

            var temporary = target + ".tmp";
            File.Copy(file, temporary, overwrite: true);
            File.Move(temporary, target, overwrite: true);
        }
    }

    /// <summary>
    /// Löscht Sicherungen, die älter als erlaubt sind oder über die erlaubte Anzahl hinausgehen.
    /// Die neueste bleibt immer. Dateien ohne Manifest werden nie angerührt.
    /// </summary>
    private void Cleanup(string folder, BackupRetention retention)
    {
        var backups = ReadManifests(folder, isAdditional: false).OrderByDescending(backup => backup.CreatedUtc).ToArray();
        var oldest = Now - TimeSpan.FromDays(retention.KeepDays);
        for (var index = 1; index < backups.Length; index++)
        {
            if (index >= retention.KeepCount || backups[index].CreatedUtc < oldest)
            {
                WorkspaceCoordinator.TryDelete(backups[index].Path);
                WorkspaceCoordinator.TryDelete(backups[index].Path + ManifestExtension);
            }
        }
    }

    private async Task<string?> AdditionalBackupFolderAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(AdditionalLocation))
        {
            return null;
        }

        var workspaceId = await ReadMetadataAsync("workspace_id", cancellationToken) ?? "unbekannt";
        return Path.Combine(Path.GetFullPath(AdditionalLocation), AdditionalRootName, workspaceId, FolderName);
    }

    private async Task AttachAsync(string path, CancellationToken cancellationToken)
    {
        // Ohne KEY verwendet SQLCipher den Schlüssel der offenen Datenbank; eine Datei mit
        // anderem Schlüssel wird abgewiesen.
        await using var command = _connection.CreateCommand();
        command.CommandText = "ATTACH DATABASE $path AS pruefung;";
        command.Parameters.AddWithValue("$path", path);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task DetachAsync()
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = "DETACH DATABASE pruefung;";
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Integritätsprüfung und Plausibilität; gibt die Schema-Version zurück.</summary>
    private async Task<int> VerifyAttachedAsync(CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = "PRAGMA pruefung.integrity_check;";
        var result = Convert.ToString(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        if (!string.Equals(result, "ok", StringComparison.Ordinal))
        {
            throw new WorkspaceException(InfrastructureTexts.Get("Backup.Error.Integrity"));
        }

        command.CommandText = "PRAGMA pruefung.user_version;";
        var schemaVersion = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        if (schemaVersion < 1 || schemaVersion > SchemaMigrations.CurrentVersion)
        {
            throw new WorkspaceException(InfrastructureTexts.Get("Backup.Error.Integrity"));
        }

        if (schemaVersion >= 2)
        {
            _ = await CountAsync("contracts", cancellationToken);
        }

        return schemaVersion;
    }

    private async Task<int> CountAsync(string table, CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = $"SELECT count(*) FROM pruefung.{table};";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    private async Task<BackupRetention> ReadRetentionAsync(CancellationToken cancellationToken)
    {
        var count = int.TryParse(await ReadMetadataAsync("backup_keep_count", cancellationToken), NumberStyles.None, CultureInfo.InvariantCulture, out var c)
            ? c : BackupRetention.Default.KeepCount;
        var days = int.TryParse(await ReadMetadataAsync("backup_keep_days", cancellationToken), NumberStyles.None, CultureInfo.InvariantCulture, out var d)
            ? d : BackupRetention.Default.KeepDays;
        var retention = new BackupRetention(count, days);
        return retention.IsValid ? retention : BackupRetention.Default;
    }

    private async Task<string?> ReadMetadataAsync(string key, CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = "SELECT value FROM app_metadata WHERE key = $key;";
        command.Parameters.AddWithValue("$key", key);
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    private async Task SetMetadataAsync(string key, int value, CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = """
            INSERT INTO app_metadata(key, value) VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value.ToString(CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static IEnumerable<BackupInfo> ReadManifests(string folder, bool isAdditional)
    {
        if (!Directory.Exists(folder))
        {
            yield break;
        }

        foreach (var manifest in Directory.EnumerateFiles(folder, "*.db" + ManifestExtension))
        {
            BackupManifest? data;
            try
            {
                data = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(manifest), JsonOptions);
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var path = manifest[..^ManifestExtension.Length];
            if (data is null || !File.Exists(path))
            {
                continue;
            }

            yield return new BackupInfo(path, data.CreatedUtc, data.Reason, data.SchemaVersion, data.DataVersion,
                data.Sha256, data.SizeBytes, data.ComputerName, isAdditional);
        }
    }

    private static void WriteManifest(BackupInfo info)
    {
        var manifest = new BackupManifest(info.CreatedUtc, info.Reason, info.SchemaVersion, info.DataVersion,
            info.Sha256, info.SizeBytes, info.ComputerName, Verified: true);
        var path = info.Path + ManifestExtension;
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(manifest, JsonOptions));
        File.Move(temporary, path, overwrite: true);
    }

    private static string UniquePath(string folder, string baseName)
    {
        var path = Path.Combine(folder, baseName + ".db");
        for (var counter = 2; File.Exists(path); counter++)
        {
            path = Path.Combine(folder, $"{baseName}-{counter}.db");
        }

        return path;
    }

    private static string ReasonName(BackupReason reason) => reason switch
    {
        BackupReason.Daily => "taeglich",
        BackupReason.Manual => "manuell",
        BackupReason.BeforeMigration => "vor-migration",
        BackupReason.BeforeConflictResolution => "vor-konflikt",
        _ => "sicherung",
    };

    /// <summary>Begleitdatei ohne fachliche Inhalte.</summary>
    private sealed record BackupManifest(
        DateTimeOffset CreatedUtc,
        BackupReason Reason,
        int SchemaVersion,
        long DataVersion,
        string Sha256,
        long SizeBytes,
        string ComputerName,
        bool Verified);
}
