namespace ContractTracker.Domain.Contracts;

/// <summary>
/// An einen Vertrag angehängte Datei. Der Inhalt liegt verschlüsselt im Arbeitsbereich;
/// <see cref="Sha256"/> ist die Prüfsumme des Originalinhalts.
/// </summary>
public sealed record Attachment(
    Guid Id,
    Guid ContractId,
    string FileName,
    long SizeBytes,
    string Sha256,
    DateTimeOffset AddedUtc);
