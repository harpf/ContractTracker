using ContractTracker.Infrastructure.Localization;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ContractTracker.Application.Contracts;
using ContractTracker.Application.Workspaces;
using ContractTracker.Domain.Contracts;
using ContractTracker.Infrastructure.Workspaces;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Contracts;

/// <summary>
/// Legt Anhänge verschlüsselt im Unterordner „Anhaenge" neben der Datenbank ab.
/// </summary>
/// <remarks>
/// Dateiformat: Kennung „CTA1", 12 Byte Nonce, 16 Byte Tag, danach der mit AES-256-GCM
/// verschlüsselte Inhalt. Die Anhang-ID ist als zusätzliche Daten gebunden, damit eine
/// Datei nicht unbemerkt gegen eine andere getauscht werden kann. Der Schlüssel wird beim
/// ersten Anhang zufällig erzeugt und nur in der verschlüsselten Datenbank gespeichert.
/// </remarks>
internal sealed class SqliteAttachmentStore : IAttachmentStore, IDisposable
{
    public const string FolderName = "Anhaenge";

    private const string KeyName = "attachment_key_v1";
    private const string FileExtension = StoredFileExtension;

    /// <summary>Endung der verschlüsselten Anhangdateien; auch für Sicherung und Wiederherstellung.</summary>
    internal const string StoredFileExtension = ".cta";
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private static readonly byte[] Magic = "CTA1"u8.ToArray();

    private readonly SqliteConnection _connection;
    private readonly SqliteGate _gate;
    private readonly TimeProvider _timeProvider;
    private readonly string _computerName;
    private readonly string _folder;
    private readonly string _viewingFolder;
    private byte[]? _key;

    public SqliteAttachmentStore(
        SqliteConnection connection,
        SqliteGate gate,
        string workspacePath,
        TimeProvider timeProvider,
        string computerName)
    {
        _connection = connection;
        _gate = gate;
        _timeProvider = timeProvider;
        _computerName = computerName;
        _folder = Path.Combine(workspacePath, FolderName);
        _viewingFolder = Path.Combine(ViewingRoot, Guid.NewGuid().ToString("N"));
    }

    /// <summary>Lokaler Temp-Ordner für entschlüsselte Ansichtskopien aller Sitzungen.</summary>
    public static string ViewingRoot => Path.Combine(Path.GetTempPath(), "ContractTracker", "Ansicht");

    /// <summary>Entfernt liegengebliebene Ansichtskopien früherer Sitzungen.</summary>
    public static void CleanupViewingRoot() => TryDeleteDirectory(ViewingRoot);

    public Task<IReadOnlyList<StoredAttachment>> ListAsync(Guid contractId, CancellationToken cancellationToken = default)
    {
        return _gate.RunAsync(async () =>
        {
            await using var command = _connection.CreateCommand();
            command.CommandText = """
                SELECT id, contract_id, file_name, size_bytes, sha256, added_utc
                FROM attachments
                WHERE contract_id = $contractId
                ORDER BY added_utc, file_name COLLATE NOCASE;
                """;
            command.Parameters.AddWithValue("$contractId", contractId.ToString("D"));

            var result = new List<StoredAttachment>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var attachment = ReadAttachment(reader);
                result.Add(new StoredAttachment(attachment, !File.Exists(StoragePath(attachment.Id))));
            }

            return (IReadOnlyList<StoredAttachment>)result;
        });
    }

    public async Task<Attachment> AddAsync(Guid contractId, string sourcePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        _gate.EnsureWritable();

        var source = new FileInfo(sourcePath);
        if (!source.Exists)
        {
            throw new WorkspaceException(InfrastructureTexts.Format("Attachment.Error.SourceNotFound", source.Name));
        }

        if (source.Length > IAttachmentStore.MaxFileSizeBytes)
        {
            throw new WorkspaceException(InfrastructureTexts.Format("Attachment.Error.TooLarge", source.Name));
        }

        var content = await File.ReadAllBytesAsync(source.FullName, cancellationToken);
        var attachment = new Attachment(
            Guid.NewGuid(),
            contractId,
            source.Name,
            content.LongLength,
            Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(),
            _timeProvider.GetUtcNow());

        return await _gate.RunAsync(async () =>
        {
            if (!await ContractExistsAsync(contractId, cancellationToken))
            {
                throw new WorkspaceException(InfrastructureTexts.Get("Attachment.Error.SaveContractFirst"));
            }

            var key = await GetOrCreateKeyAsync(cancellationToken);
            await WriteEncryptedAsync(attachment.Id, content, key, cancellationToken);

            try
            {
                await using var transaction = (SqliteTransaction)await _connection.BeginTransactionAsync(cancellationToken);
                await using (var insert = _connection.CreateCommand())
                {
                    insert.Transaction = transaction;
                    insert.CommandText = """
                        INSERT INTO attachments(id, contract_id, file_name, size_bytes, sha256, added_utc)
                        VALUES ($id, $contractId, $fileName, $size, $sha, $added);
                        """;
                    insert.Parameters.AddWithValue("$id", attachment.Id.ToString("D"));
                    insert.Parameters.AddWithValue("$contractId", contractId.ToString("D"));
                    insert.Parameters.AddWithValue("$fileName", attachment.FileName);
                    insert.Parameters.AddWithValue("$size", attachment.SizeBytes);
                    insert.Parameters.AddWithValue("$sha", attachment.Sha256);
                    insert.Parameters.AddWithValue("$added", attachment.AddedUtc.ToString("O", CultureInfo.InvariantCulture));
                    await insert.ExecuteNonQueryAsync(cancellationToken);
                }

                await ChangeLogWriter.WriteAsync(
                    _connection, transaction, contractId, Now(), "Datei hinzugefügt", "Datei",
                    null, attachment.FileName, _computerName, null, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                File.Delete(StoragePath(attachment.Id));
                throw;
            }

            return attachment;
        });
    }

    public async Task ExportAsync(Guid attachmentId, Stream target, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        var (_, content) = await ReadDecryptedAsync(attachmentId, cancellationToken);
        await target.WriteAsync(content, cancellationToken);
    }

    public async Task<string> ExtractForViewingAsync(Guid attachmentId, CancellationToken cancellationToken = default)
    {
        var (attachment, content) = await ReadDecryptedAsync(attachmentId, cancellationToken);

        // Eigener Unterordner je Öffnen, damit der Originalname erhalten bleibt.
        var folder = Path.Combine(_viewingFolder, Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, SafeFileName(attachment.FileName));
        await File.WriteAllBytesAsync(path, content, cancellationToken);
        return path;
    }

    public Task DeleteAsync(Guid attachmentId, CancellationToken cancellationToken = default)
    {
        _gate.EnsureWritable();
        return _gate.RunAsync(async () =>
        {
            var attachment = await FindAsync(attachmentId, cancellationToken)
                ?? throw new WorkspaceException(InfrastructureTexts.Get("Attachment.Error.NotFound"));

            await using (var transaction = (SqliteTransaction)await _connection.BeginTransactionAsync(cancellationToken))
            {
                await using (var delete = _connection.CreateCommand())
                {
                    delete.Transaction = transaction;
                    delete.CommandText = "DELETE FROM attachments WHERE id = $id;";
                    delete.Parameters.AddWithValue("$id", attachmentId.ToString("D"));
                    await delete.ExecuteNonQueryAsync(cancellationToken);
                }

                await ChangeLogWriter.WriteAsync(
                    _connection, transaction, attachment.ContractId, Now(), "Datei entfernt", "Datei",
                    attachment.FileName, null, _computerName, null, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            // Erst nach erfolgreichem Commit löschen; eine liegengebliebene Datei bleibt unlesbar.
            if (File.Exists(StoragePath(attachmentId)))
            {
                File.Delete(StoragePath(attachmentId));
            }

            return true;
        });
    }

    /// <summary>Löscht die entschlüsselten Ansichtskopien dieser Sitzung.</summary>
    public void Dispose() => TryDeleteDirectory(_viewingFolder);

    internal string StoragePath(Guid attachmentId) => Path.Combine(_folder, attachmentId.ToString("N") + FileExtension);

    private Task<(Attachment Attachment, byte[] Content)> ReadDecryptedAsync(Guid attachmentId, CancellationToken cancellationToken)
    {
        return _gate.RunAsync(async () =>
        {
            var attachment = await FindAsync(attachmentId, cancellationToken)
                ?? throw new WorkspaceException(InfrastructureTexts.Get("Attachment.Error.NotFound"));
            var path = StoragePath(attachmentId);
            if (!File.Exists(path))
            {
                throw new WorkspaceException(InfrastructureTexts.Format("Attachment.Error.Missing", attachment.FileName, FolderName));
            }

            var key = await GetOrCreateKeyAsync(cancellationToken);
            var stored = await File.ReadAllBytesAsync(path, cancellationToken);
            var content = Decrypt(attachmentId, stored, key, attachment.FileName);

            if (!string.Equals(Convert.ToHexString(SHA256.HashData(content)), attachment.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new WorkspaceException(InfrastructureTexts.Format("Attachment.Error.Checksum", attachment.FileName));
            }

            return (attachment, content);
        });
    }

    private async Task WriteEncryptedAsync(Guid attachmentId, byte[] content, byte[] key, CancellationToken cancellationToken)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var tag = new byte[TagSize];
        var cipher = new byte[content.Length];
        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Encrypt(nonce, content, cipher, tag, AssociatedData(attachmentId));
        }

        Directory.CreateDirectory(_folder);
        var path = StoragePath(attachmentId);
        var temporary = path + ".tmp";
        await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.WriteThrough))
        {
            await stream.WriteAsync(Magic, cancellationToken);
            await stream.WriteAsync(nonce, cancellationToken);
            await stream.WriteAsync(tag, cancellationToken);
            await stream.WriteAsync(cipher, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }

        File.Move(temporary, path, overwrite: false);
    }

    private static byte[] Decrypt(Guid attachmentId, byte[] stored, byte[] key, string fileName)
    {
        var headerSize = Magic.Length + NonceSize + TagSize;
        if (stored.Length < headerSize || !stored.AsSpan(0, Magic.Length).SequenceEqual(Magic))
        {
            throw new WorkspaceException(InfrastructureTexts.Format("Attachment.Error.Format", fileName));
        }

        var nonce = stored.AsSpan(Magic.Length, NonceSize);
        var tag = stored.AsSpan(Magic.Length + NonceSize, TagSize);
        var cipher = stored.AsSpan(headerSize);
        var content = new byte[cipher.Length];
        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, content, AssociatedData(attachmentId));
        }
        catch (AuthenticationTagMismatchException exception)
        {
            throw new WorkspaceException(InfrastructureTexts.Format("Attachment.Error.Damaged", fileName), exception);
        }

        return content;
    }

    private static byte[] AssociatedData(Guid attachmentId) =>
        Encoding.UTF8.GetBytes($"ContractTracker-Anhang-v1:{attachmentId:D}");

    private async Task<byte[]> GetOrCreateKeyAsync(CancellationToken cancellationToken)
    {
        if (_key is not null)
        {
            return _key;
        }

        await using (var select = _connection.CreateCommand())
        {
            select.CommandText = "SELECT value FROM app_metadata WHERE key = $key;";
            select.Parameters.AddWithValue("$key", KeyName);
            if (await select.ExecuteScalarAsync(cancellationToken) is string existing)
            {
                _key = Convert.FromBase64String(existing);
                return _key;
            }
        }

        var key = RandomNumberGenerator.GetBytes(32);
        await using (var insert = _connection.CreateCommand())
        {
            insert.CommandText = "INSERT INTO app_metadata(key, value) VALUES ($key, $value);";
            insert.Parameters.AddWithValue("$key", KeyName);
            insert.Parameters.AddWithValue("$value", Convert.ToBase64String(key));
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        _key = key;
        return key;
    }

    private async Task<bool> ContractExistsAsync(Guid contractId, CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM contracts WHERE id = $id;";
        command.Parameters.AddWithValue("$id", contractId.ToString("D"));
        return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture) > 0;
    }

    private async Task<Attachment?> FindAsync(Guid attachmentId, CancellationToken cancellationToken)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = """
            SELECT id, contract_id, file_name, size_bytes, sha256, added_utc
            FROM attachments WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", attachmentId.ToString("D"));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadAttachment(reader) : null;
    }

    private static Attachment ReadAttachment(SqliteDataReader reader) => new(
        Guid.Parse(reader.GetString(0)),
        Guid.Parse(reader.GetString(1)),
        reader.GetString(2),
        reader.GetInt64(3),
        reader.GetString(4),
        DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

    private string Now() => _timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);

    /// <summary>
    /// Entfernt Pfadanteile und auf Windows oder macOS ungültige Zeichen. Bewusst ohne
    /// <see cref="Path.GetFileName(string)"/>: Unter Windows würde „a:b.pdf" als Laufwerk
    /// gelesen und der Teil vor dem Doppelpunkt verschwinden.
    /// </summary>
    internal static string SafeFileName(string fileName)
    {
        var normalized = fileName.Replace('\\', '/');
        var name = normalized[(normalized.LastIndexOf('/') + 1)..];
        var invalid = Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '/', '\\', '|', '?', '*']).ToHashSet();
        var cleaned = new string(name.Select(character => invalid.Contains(character) || char.IsControl(character) ? '_' : character).ToArray()).Trim(' ', '.');
        return cleaned.Length == 0 ? "Anhang" : cleaned;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
            // Eine noch geöffnete Datei (z. B. im PDF-Programm) wird beim nächsten Start entfernt.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
