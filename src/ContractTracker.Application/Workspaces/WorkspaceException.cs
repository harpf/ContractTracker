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
