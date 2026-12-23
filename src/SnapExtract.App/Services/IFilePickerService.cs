namespace SnapExtract.App.Services;

// Keeps the modal dialog out of the view model.
public interface IFilePickerService
{
    /// <summary>Shows an Open dialog filtered to the given extensions; returns the chosen path or null when cancelled.</summary>
    string? PickImageFile(IReadOnlyList<string> extensions);
}
