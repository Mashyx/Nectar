using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

namespace Nectar.Public.Services;

/// <summary>Opens the system file dialogs and uses the clipboard of the main window, so view models need no view.</summary>
public sealed class FileDialogService
{
    private static readonly FilePickerFileType BingoBoardFileType = new("Nectar bingo board")
    {
        Patterns = ["*.nectarbingo", "*.json"]
    };

    private static TopLevel? MainWindow =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    /// <summary>Lets the player pick a board file and returns its text, or null when they cancel.</summary>
    public async Task<string?> OpenBingoBoardAsync()
    {
        if (MainWindow is not { } window)
            return null;

        IReadOnlyList<IStorageFile> files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import bingo board",
            AllowMultiple = false,
            FileTypeFilter = [BingoBoardFileType]
        });

        if (files.Count == 0)
            return null;

        await using Stream stream = await files[0].OpenReadAsync();
        using StreamReader reader = new(stream);
        return await reader.ReadToEndAsync();
    }

    /// <summary>Lets the player choose where to save a PNG image. Returns false when they cancel.</summary>
    public async Task<bool> SaveImageAsync(string suggestedFileName, Action<Stream> writeImage)
    {
        if (MainWindow is not { } window)
            return false;

        IStorageFile? file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save board image",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "png",
            FileTypeChoices = [FilePickerFileTypes.ImagePng],
            ShowOverwritePrompt = true
        });

        if (file is null)
            return false;

        await using Stream stream = await file.OpenWriteAsync();
        if (stream.CanSeek)
            stream.SetLength(0);

        writeImage(stream);
        return true;
    }

    /// <summary>Lets the player choose where to save a board file. Returns false when they cancel.</summary>
    public async Task<bool> SaveBingoBoardAsync(string suggestedFileName, string content)
    {
        if (MainWindow is not { } window)
            return false;

        IStorageFile? file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export bingo board",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "nectarbingo",
            FileTypeChoices = [BingoBoardFileType],
            ShowOverwritePrompt = true
        });

        if (file is null)
            return false;

        await using Stream stream = await file.OpenWriteAsync();
        if (stream.CanSeek)
            stream.SetLength(0);

        await using StreamWriter writer = new(stream);
        await writer.WriteAsync(content);
        return true;
    }

    /// <summary>
    /// Puts text on the clipboard. Avalonia hands clipboard data out lazily, which other apps do not always manage to
    /// read, so the text is flushed to make it a plain, permanent clipboard entry. Returns false when it failed.
    /// </summary>
    public async Task<bool> CopyTextAsync(string text)
    {
        if (MainWindow?.Clipboard is not { } clipboard)
            return false;

        try
        {
            await clipboard.SetTextAsync(text);
            await clipboard.FlushAsync();
            return true;
        }
        catch (Exception exception)
        {
            Console.WriteLine(exception);
            return false;
        }
    }
}
