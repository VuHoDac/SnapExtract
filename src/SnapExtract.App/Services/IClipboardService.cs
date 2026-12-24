namespace SnapExtract.App.Services;

// Keeps the system clipboard out of the view model.
public interface IClipboardService
{
    /// <summary>Places text on the clipboard; returns false when another program is blocking it.</summary>
    bool TrySetText(string text);
}
