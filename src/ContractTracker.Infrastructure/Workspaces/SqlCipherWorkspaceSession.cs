using ContractTracker.Application.Contracts;
using ContractTracker.Application.Workspaces;
using ContractTracker.Infrastructure.Contracts;
using Microsoft.Data.Sqlite;

namespace ContractTracker.Infrastructure.Workspaces;

internal sealed class SqlCipherWorkspaceSession : IWorkspaceSession
{
    private readonly SqliteConnection _connection;
    private readonly SqliteGate _gate = new();
    private readonly SqliteContractRepository _contracts;
    private readonly SqliteAttachmentStore _attachments;

    public SqlCipherWorkspaceSession(
        SqliteConnection connection,
        WorkspaceInfo info,
        TimeProvider timeProvider,
        string computerName)
    {
        _connection = connection;
        Info = info;
        _contracts = new SqliteContractRepository(connection, _gate, timeProvider, computerName);
        _attachments = new SqliteAttachmentStore(connection, _gate, info.WorkspacePath, timeProvider, computerName);
    }

    public WorkspaceInfo Info { get; }

    public IContractRepository Contracts => _contracts;

    public ICategoryRepository Categories => _contracts;

    public IAttachmentStore Attachments => _attachments;

    public ValueTask DisposeAsync()
    {
        _attachments.Dispose();
        _gate.Dispose();
        return _connection.DisposeAsync();
    }
}
