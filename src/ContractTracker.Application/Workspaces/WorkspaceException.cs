using ContractTracker.Application.Localization;

namespace ContractTracker.Application.Workspaces;

/// <summary>
/// Der Arbeitsbereich konnte nicht erstellt oder geöffnet werden. Die Meldung ist für die
/// Anzeige in der Oberfläche gedacht.
/// </summary>
public class WorkspaceException : Exception
{
    public WorkspaceException(string message)
        : base(message)
    {
    }

    public WorkspaceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Passwort falsch oder Datei keine (verschlüsselte) ContractTracker-Datenbank.
/// </summary>
public sealed class WorkspaceAuthenticationException : WorkspaceException
{
    private static string DefaultMessage => ApplicationTexts.Get("Workspace.Error.Authentication");

    public WorkspaceAuthenticationException()
        : base(DefaultMessage)
    {
    }

    public WorkspaceAuthenticationException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
    }
}

/// <summary>Ein anderer Computer oder eine andere Instanz nutzt den Arbeitsbereich.</summary>
public sealed class WorkspaceInUseException : WorkspaceException
{
    public WorkspaceInUseException(WorkspaceUsage usage)
        : base(ApplicationTexts.Format(
            usage.IsStale ? "Workspace.Error.InUseStale" : "Workspace.Error.InUse",
            usage.ComputerName,
            usage.RenewedUtc.ToLocalTime().ToString("g", Domain.Localization.TextCulture.Current)))
    {
        Usage = usage;
    }

    public WorkspaceUsage Usage { get; }
}

/// <summary>Schreiben ist in dieser Sitzung nicht erlaubt.</summary>
public sealed class WorkspaceReadOnlyException : WorkspaceException
{
    public WorkspaceReadOnlyException()
        : base(ApplicationTexts.Get("Workspace.Error.ReadOnly"))
    {
    }
}

/// <summary>
/// Die Änderung ist lokal gespeichert, aber der Arbeitsbereich wurde inzwischen anderswo
/// geändert. Nichts wurde überschrieben; mit <see cref="IWorkspaceSession.ResolveConflictAsync"/> entscheiden.
/// </summary>
public sealed class WorkspaceConflictException : WorkspaceException
{
    public WorkspaceConflictException()
        : base(ApplicationTexts.Get("Workspace.Error.Conflict"))
    {
    }
}
