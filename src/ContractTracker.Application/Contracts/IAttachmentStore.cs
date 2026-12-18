using ContractTracker.Domain.Contracts;

namespace ContractTracker.Application.Contracts;

/// <summary>Anhang mit Angabe, ob die Datei im Arbeitsbereich vorhanden ist.</summary>
public sealed record StoredAttachment(Attachment Attachment, bool IsMissing);

/// <summary>
/// Verschlüsselte Ablage von Vertragsdateien im Arbeitsbereich. Hinzufügen und Entfernen
/// wirken sofort und werden im Änderungsprotokoll des Vertrags festgehalten.
/// </summary>
public interface IAttachmentStore
{
    /// <summary>Grösste zulässige Datei (100 MB); die Datei wird beim Verschlüsseln vollständig gelesen.</summary>
    const long MaxFileSizeBytes = 100L * 1024 * 1024;

    Task<IReadOnlyList<StoredAttachment>> ListAsync(Guid contractId, CancellationToken cancellationToken = default);

    /// <summary>Kopiert die Datei verschlüsselt in den Arbeitsbereich. Der Vertrag muss gespeichert sein.</summary>
    Task<Attachment> AddAsync(Guid contractId, string sourcePath, CancellationToken cancellationToken = default);

    /// <summary>Schreibt den entschlüsselten, geprüften Inhalt in <paramref name="target"/>.</summary>
    Task ExportAsync(Guid attachmentId, Stream target, CancellationToken cancellationToken = default);

    /// <summary>
    /// Entschlüsselt die Datei in einen lokalen Temp-Ordner zum Ansehen und gibt den Pfad zurück.
    /// Der Ordner wird beim Schliessen der Sitzung geleert.
    /// </summary>
    Task<string> ExtractForViewingAsync(Guid attachmentId, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid attachmentId, CancellationToken cancellationToken = default);
}
