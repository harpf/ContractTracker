using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ContractTracker.Desktop.Localization;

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

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText) =>
        await ChooseAsync(title, message, [confirmText]) == 0;

    public async Task<int?> ChooseAsync(string title, string message, IReadOnlyList<string> options)
    {
        if (_topLevel() is not Window owner)
        {
            return null;
        }

        var dialog = new Window
        {
            Title = title,
            Width = 600,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };

        var cancel = new Button { Content = DesktopTexts.Get("Dialog_Cancel"), IsCancel = true, IsDefault = true, Padding = new Thickness(16, 8) };
        cancel.Click += (_, _) => dialog.Close(-1);
        // Umbrechend, damit auch lange Antworten (z. B. in der Konfliktfrage) vollständig sichtbar sind.
        var buttons = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            ItemSpacing = 8,
            LineSpacing = 8,
            Children = { cancel },
        };

        for (var index = 0; index < options.Count; index++)
        {
            var choice = index;
            var button = new Button { Content = options[index], Padding = new Thickness(16, 8) };
            if (index == 0)
            {
                button.Classes.Add("accent");
            }

            button.Click += (_, _) => dialog.Close(choice);
            buttons.Children.Add(button);
        }

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 16,
            Children =
            {
                new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                buttons,
            },
        };

        dialog.Opened += (_, _) => cancel.Focus();
        var result = await dialog.ShowDialog<int>(owner);
        return result >= 0 ? result : null;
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
