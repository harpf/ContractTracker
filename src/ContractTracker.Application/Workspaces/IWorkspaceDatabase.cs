using ContractTracker.Application.Contracts;

namespace ContractTracker.Application.Workspaces;

public interface IWorkspaceDatabase
{
    Task<IWorkspaceSession> CreateAsync(
        string workspacePath,
        string password,
        CancellationToken cancellationToken = default);

    /// <exception cref="WorkspaceInUseException">
    /// Ein anderer Computer (oder eine andere Instanz) meldet die Nutzung. Mit
    /// <see cref="WorkspaceOpenMode.ReadOnly"/> oder, bei veralteter Meldung,
    /// <see cref="WorkspaceOpenMode.TakeOver"/> erneut öffnen.
    /// </exception>
    Task<IWorkspaceSession> OpenAsync(
        string workspacePath,
        string password,
        WorkspaceOpenMode mode = WorkspaceOpenMode.Normal,
        CancellationToken cancellationToken = default);
}

public enum WorkspaceOpenMode
{
    /// <summary>Exklusiv öffnen; scheitert an einer fremden Nutzungsmeldung.</summary>
    Normal,

    /// <summary>Nur lesen; schreibt keine Nutzungsmeldung und nichts zurück.</summary>
    ReadOnly,

    /// <summary>Eine veraltete fremde Nutzungsmeldung nach Warnung übernehmen.</summary>
    TakeOver,
}

/// <summary>
/// Entsperrter Arbeitsbereich. Gearbeitet wird in einer lokalen, verschlüsselten
/// Arbeitskopie; jede Änderung wird sofort atomar in den Arbeitsbereich zurückgeschrieben.
/// Das Passwort selbst wird nicht aufbewahrt.
/// </summary>
public interface IWorkspaceSession : IAsyncDisposable
{
    WorkspaceInfo Info { get; }

    IContractRepository Contracts { get; }

    ICategoryRepository Categories { get; }

    IAttachmentStore Attachments { get; }

    IWorkspaceBackups Backups { get; }

    /// <summary>Warum nur gelesen werden darf; <see cref="ReadOnlyReason.None"/> heisst schreibbar.</summary>
    ReadOnlyReason ReadOnlyReason { get; }

    bool IsReadOnly => ReadOnlyReason != ReadOnlyReason.None;

    /// <summary>Wer den Arbeitsbereich zuletzt belegt hat, falls lesend wegen fremder Nutzung.</summary>
    WorkspaceUsage? OtherUsage { get; }

    /// <summary>Der Arbeitsbereich wurde seit dem letzten Rückschreiben anderswo geändert.</summary>
    bool HasConflict { get; }

    /// <summary>Zeitpunkt des letzten erfolgreichen Rückschreibens in den Arbeitsbereich.</summary>
    DateTimeOffset? LastSavedUtc { get; }

    /// <summary>
    /// Zustand hat sich ausserhalb eines Aufrufs geändert, z. B. Nutzungsmeldung verloren.
    /// Wird nicht auf dem UI-Thread ausgelöst.
    /// </summary>
    event EventHandler? StateChanged;

    /// <summary>
    /// Löst einen Konflikt. Der jeweils andere Stand bleibt als verschlüsselte
    /// Konfliktkopie im Ordner „Konflikte" erhalten; vorher wird gesichert.
    /// </summary>
    Task<string> ResolveConflictAsync(ConflictChoice choice, CancellationToken cancellationToken = default);

    /// <summary>
    /// Wechselt eine lesende Sitzung zum Bearbeiten, ohne erneute Passworteingabe: übernimmt
    /// die Nutzungsmeldung und lädt den aktuellen Stand aus dem Arbeitsbereich. Liefert
    /// <c>false</c>, wenn der Stand im Arbeitsbereich noch älter als der zuletzt bekannte ist.
    /// </summary>
    /// <exception cref="WorkspaceInUseException">
    /// Ein anderer Computer nutzt den Arbeitsbereich noch, oder die Meldung ist veraltet und
    /// <paramref name="takeOverStale"/> nicht gesetzt.
    /// </exception>
    Task<bool> SwitchToWritableAsync(bool takeOverStale = false, CancellationToken cancellationToken = default);
}

public enum ReadOnlyReason
{
    None,

    /// <summary>Beim Öffnen so gewählt, weil ein anderer Computer den Arbeitsbereich nutzt.</summary>
    InUseElsewhere,

    /// <summary>Der Stand im Arbeitsbereich ist älter als der auf diesem Computer zuletzt gespeicherte.</summary>
    OlderThanKnown,

    /// <summary>Die eigene Nutzungsmeldung wurde während der Sitzung übernommen oder entfernt.</summary>
    UsageLost,
}

public enum ConflictChoice
{
    /// <summary>Stand im Arbeitsbereich behalten; eigene Änderungen als Konfliktkopie sichern.</summary>
    KeepWorkspace,

    /// <summary>Eigenen Stand zurückschreiben; den Stand im Arbeitsbereich als Konfliktkopie sichern.</summary>
    KeepMine,
}

/// <summary>Nutzungsmeldung ohne fachliche Inhalte.</summary>
public sealed record WorkspaceUsage(string ComputerName, DateTimeOffset StartedUtc, DateTimeOffset RenewedUtc, bool IsStale);

public sealed record WorkspaceInfo(
    string WorkspacePath,
    int SchemaVersion,
    string EncryptionProvider);
