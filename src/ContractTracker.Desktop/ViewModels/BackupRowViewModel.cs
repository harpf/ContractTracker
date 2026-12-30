using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using ContractTracker.Application.Workspaces;
using ContractTracker.Desktop.Localization;
using ContractTracker.Domain.Localization;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>Zeile der Sicherungsliste in den Einstellungen.</summary>
public sealed class BackupRowViewModel
{
    public BackupRowViewModel(BackupInfo backup, Func<BackupRowViewModel, Task> restore)
    {
        Backup = backup;
        RestoreCommand = new AsyncRelayCommand(() => restore(this));
    }

    public BackupInfo Backup { get; }

    public IAsyncRelayCommand RestoreCommand { get; }

    public string Title => $"{FormatTime(Backup.CreatedUtc)} · {ReasonText(Backup.Reason)}";

    public string Details => string.Join(" · ",
        DesktopTexts.Get(Backup.IsAdditionalLocation ? "Backup_LocationAdditional" : "Backup_LocationWorkspace"),
        AttachmentRowViewModel.FormatSize(Backup.SizeBytes),
        Backup.ComputerName);

    public static string FormatTime(DateTimeOffset utc) =>
        utc.ToLocalTime().ToString("g", TextCulture.Current);

    public static string ReasonText(BackupReason reason) =>
        Enum.IsDefined(reason)
            ? DesktopTexts.Get($"Backup_Reason_{reason}")
            : reason.ToString();
}
