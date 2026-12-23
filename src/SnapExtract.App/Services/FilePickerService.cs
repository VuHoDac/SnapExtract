using Microsoft.Win32;

namespace SnapExtract.App.Services;

internal sealed class FilePickerService : IFilePickerService
{
    public string? PickImageFile(IReadOnlyList<string> extensions)
    {
        var patterns = string.Join(';', extensions.Select(e => "*" + e));
        var dialog = new OpenFileDialog
        {
            Title = "Open image",
            Filter = $"Images (PNG, JPEG, TIFF, BMP)|{patterns}",
            CheckFileExists = true,
            Multiselect = false,
        };

        var owner = System.Windows.Application.Current?.MainWindow;
        var accepted = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return accepted == true ? dialog.FileName : null;
    }
}
