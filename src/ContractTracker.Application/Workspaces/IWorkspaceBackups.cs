namespace ContractTracker.Application.Workspaces;

/// <summary>
/// Verschlüsselte, geprüfte Sicherungen im Ordner „Sicherungen" des Arbeitsbereichs und
/// optional an einem zusätzlichen Ort. Eine Sicherung gilt erst als vorhanden, wenn sie
/// entschlüsselt gelesen und auf Integrität geprüft wurde.
/// </summary>
public interface IWorkspaceBackups
{
    /// <summary>Zusätzlicher Speicherort dieses Computers; <c>null</c> = keiner.</summary>
    string? AdditionalLocation { get; set; }

    /// <summary>Ergebnis des letzten Versuchs, an den zusätzlichen Ort zu sichern.</summary>
    AdditionalLocationStatus AdditionalStatus { get; }

    /// <summary>Fehler der letzten automatischen Sicherung; <c>null</c>, wenn sie gelungen ist.</summary>
    string? LastAutomaticError { get; }

    Task<BackupRetention> GetRetentionAsync(CancellationToken cancellationToken = default);

    /// <exception cref="ArgumentOutOfRangeException">Werte ausserhalb der erlaubten Grenzen.</exception>
    Task SaveRetentionAsync(BackupRetention retention, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Erstellt und prüft eine Sicherung und bereinigt danach nach den Aufbewahrungsregeln.</summary>
    Task<BackupInfo> CreateAsync(BackupReason reason, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stellt eine Sicherung in einen leeren Ordner wieder her (Datenbank und, soweit
    /// vorhanden, Anhänge) und prüft das Ergebnis. Der laufende Arbeitsbereich bleibt unberührt.
    /// </summary>
    Task<RestoreResult> RestoreAsync(BackupInfo backup, string targetFolder, CancellationToken cancellationToken = default);
}

/// <summary>
/// Sicherungen werden gelöscht, wenn sie älter als <see cref="KeepDays"/> Tage sind oder
/// über die neuesten <see cref="KeepCount"/> hinausgehen. Die neueste geprüfte Sicherung
/// bleibt immer erhalten.
/// </summary>
public sealed record BackupRetention(int KeepCount, int KeepDays)
{
    public const int MinCount = 1;
    public const int MaxCount = 365;
    public const int MinDays = 1;
    public const int MaxDays = 3650;

    /// <summary>Sieben Tage laut E-10; die Anzahl ist ein Startwert und frei änderbar.</summary>
    public static BackupRetention Default { get; } = new(10, 7);

    public bool IsValid => KeepCount is >= MinCount and <= MaxCount && KeepDays is >= MinDays and <= MaxDays;
}

public enum BackupReason
{
    Daily,
    Manual,
    BeforeMigration,
    BeforeConflictResolution,
}

public sealed record BackupInfo(
    string Path,
    DateTimeOffset CreatedUtc,
    BackupReason Reason,
    int SchemaVersion,
    long DataVersion,
    string Sha256,
    long SizeBytes,
    string ComputerName,
    bool IsAdditionalLocation);

public sealed record AdditionalLocationStatus(DateTimeOffset? LastSuccessUtc, string? LastError);

public sealed record RestoreResult(string WorkspacePath, int ContractCount, int AttachmentCount, int MissingAttachmentCount);
