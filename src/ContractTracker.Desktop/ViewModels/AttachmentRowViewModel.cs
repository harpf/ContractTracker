using System;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContractTracker.Application.Contracts;
using ContractTracker.Domain.Contracts;

namespace ContractTracker.Desktop.ViewModels;

/// <summary>Zeile eines Anhangs; die Aktionen führt das Haupt-ViewModel aus.</summary>
public sealed partial class AttachmentRowViewModel : ObservableObject
{
    private readonly Func<AttachmentRowViewModel, Task> _open;
    private readonly Func<AttachmentRowViewModel, Task> _export;
    private readonly Func<AttachmentRowViewModel, Task> _delete;

    public AttachmentRowViewModel(
        StoredAttachment stored,
        Func<AttachmentRowViewModel, Task> open,
        Func<AttachmentRowViewModel, Task> export,
        Func<AttachmentRowViewModel, Task> delete)
    {
        Attachment = stored.Attachment;
        IsMissing = stored.IsMissing;
        _open = open;
        _export = export;
        _delete = delete;
    }

    public Attachment Attachment { get; }

    public bool IsMissing { get; }

    public bool IsAvailable => !IsMissing;

    public string FileName => Attachment.FileName;

    public string Details
    {
        get
        {
            var added = Attachment.AddedUtc.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.GetCultureInfo("de-CH"));
            var text = $"{FormatSize(Attachment.SizeBytes)} · hinzugefügt {added}";
            return IsMissing ? $"⚠ Datei fehlt im Arbeitsbereich · {text}" : text;
        }
    }

    [ObservableProperty] public partial bool IsConfirmingDelete { get; set; }

    [RelayCommand]
    private Task OpenAsync() => _open(this);

    [RelayCommand]
    private Task ExportAsync() => _export(this);

    [RelayCommand]
    private void AskDelete() => IsConfirmingDelete = true;

    [RelayCommand]
    private void CancelDelete() => IsConfirmingDelete = false;

    [RelayCommand]
    private Task DeleteAsync() => _delete(this);

    internal static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{(bytes / 1024d).ToString("0.#", CultureInfo.GetCultureInfo("de-CH"))} KB",
        _ => $"{(bytes / 1024d / 1024d).ToString("0.#", CultureInfo.GetCultureInfo("de-CH"))} MB",
    };
}
