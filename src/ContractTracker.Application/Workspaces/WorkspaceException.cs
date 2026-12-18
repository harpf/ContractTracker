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
    private const string DefaultMessage =
        "Der Arbeitsbereich konnte nicht entsperrt werden. Passwort oder Datei sind ungültig.";

    public WorkspaceAuthenticationException()
        : base(DefaultMessage)
    {
    }

    public WorkspaceAuthenticationException(Exception innerException)
        : base(DefaultMessage, innerException)
    {
    }
}
