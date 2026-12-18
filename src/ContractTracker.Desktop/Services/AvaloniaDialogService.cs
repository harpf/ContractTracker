using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace ContractTracker.Desktop.Services;

public sealed class AvaloniaDialogService : IDialogService
{
    private readonly Func<TopLevel?> _topLevel;

    public AvaloniaDialogService(Func<TopLevel?> topLevel)
    {
        _topLevel = topLevel;
    }

    public async Task<string?> PickFolderAsync(string title)
    {
        var storageProvider = _topLevel()?.StorageProvider;
        if (storageProvider is null || !storageProvider.CanPickFolder)
        {
            return null;
        }

        var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
        });

        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    public async Task<IReadOnlyList<string>> PickFilesAsync(string title)
    {
        var storageProvider = _topLevel()?.StorageProvider;
        if (storageProvider is null || !storageProvider.CanOpen)
        {
            return [];
        }

        var files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = true,
        });

        return files
            .Select(file => file.TryGetLocalPath())
            .OfType<string>()
            .ToArray();
    }

    public async Task<bool> SaveFileAsync(string title, string suggestedFileName, Func<Stream, Task> write)
    {
        var storageProvider = _topLevel()?.StorageProvider;
        if (storageProvider is null || !storageProvider.CanSave)
        {
            return false;
        }

        var file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedFileName,
            DefaultExtension = Path.GetExtension(suggestedFileName).TrimStart('.'),
            ShowOverwritePrompt = true,
        });

        if (file is null)
        {
            return false;
        }

        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await write(stream);
        return true;
    }

    public async Task<bool> LaunchFileAsync(string path)
    {
        var launcher = _topLevel()?.Launcher;
        return launcher is not null && await launcher.LaunchFileInfoAsync(new FileInfo(path));
    }

    public async Task<bool> SaveTextFileAsync(
        string title,
        string suggestedFileName,
        string extension,
        string fileTypeName,
        string content)
    {
        var storageProvider = _topLevel()?.StorageProvider;
        if (storageProvider is null || !storageProvider.CanSave)
        {
            return false;
        }

        var file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedFileName,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices =
            [
                new FilePickerFileType(fileTypeName) { Patterns = [$"*.{extension}"] },
            ],
        });

        if (file is null)
        {
            return false;
        }

        await using var stream = await file.OpenWriteAsync();
        stream.SetLength(0);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        await writer.WriteAsync(content);
        return true;
    }
}
