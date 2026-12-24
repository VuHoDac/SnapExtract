namespace SnapExtract.App.Services;

// Keeps the modal dialogs out of the view model.
public interface IFilePickerService
{
    /// <summary>Shows an Open dialog filtered to the given extensions; returns the chosen path or null when cancelled.</summary>
    string? PickImageFile(IReadOnlyList<string> extensions);

    /// <summary>Shows a Save dialog for a text file; returns the chosen path or null when cancelled.</summary>
    string? PickTextSavePath(string suggestedFileName);
}
