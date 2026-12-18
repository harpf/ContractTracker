using ContractTracker.Application.Contracts;

namespace ContractTracker.Application.Workspaces;

public interface IWorkspaceDatabase
{
    Task<IWorkspaceSession> CreateAsync(
        string workspacePath,
        string password,
        CancellationToken cancellationToken = default);

    Task<IWorkspaceSession> OpenAsync(
        string workspacePath,
        string password,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Entsperrter Arbeitsbereich. Solange die Sitzung besteht, bleibt die Datenbank
/// geöffnet; das Passwort selbst wird nicht aufbewahrt.
/// </summary>
public interface IWorkspaceSession : IAsyncDisposable
{
    WorkspaceInfo Info { get; }

    IContractRepository Contracts { get; }

    ICategoryRepository Categories { get; }

    IAttachmentStore Attachments { get; }
}

public sealed record WorkspaceInfo(
    string WorkspacePath,
    int SchemaVersion,
    string EncryptionProvider);
