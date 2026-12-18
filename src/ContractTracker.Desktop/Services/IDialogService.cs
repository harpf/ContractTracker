using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace ContractTracker.Desktop.Services;

public interface IDialogService
{
    /// <summary>Lässt einen Ordner wählen; <c>null</c> bei Abbruch.</summary>
    Task<string?> PickFolderAsync(string title);

    /// <summary>Speichert Text über den Speichern-Dialog; <c>false</c> bei Abbruch.</summary>
    Task<bool> SaveTextFileAsync(string title, string suggestedFileName, string extension, string fileTypeName, string content);

    /// <summary>Lässt eine oder mehrere Dateien wählen; leer bei Abbruch.</summary>
    Task<IReadOnlyList<string>> PickFilesAsync(string title);

    /// <summary>Speichern-Dialog für beliebige Inhalte; <c>false</c> bei Abbruch.</summary>
    Task<bool> SaveFileAsync(string title, string suggestedFileName, Func<Stream, Task> write);

    /// <summary>Öffnet die Datei mit dem zugeordneten Programm des Betriebssystems.</summary>
    Task<bool> LaunchFileAsync(string path);
}
