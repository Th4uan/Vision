using Avalonia.Controls;
using Avalonia.Platform.Storage;

using Vision.Desktop.Core.Backgrounds;
using Vision.Desktop.Core.Services;

namespace Vision.Desktop.Avalonia.Services;

public sealed class AvaloniaFilePickerService(Window owner) : IFilePickerService
{
    public async Task<string?> PickFileAsync(string title, string filter)
    {
        var patterns = BackgroundLibrary.FilePatterns;
        var fileType = new FilePickerFileType(title) { Patterns = patterns };
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [fileType],
        });

        if (files.Count == 0) return null;
        return files[0].TryGetLocalPath() ?? files[0].Path.LocalPath;
    }
}
