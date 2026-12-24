using System.Runtime.InteropServices;
using System.Windows;

namespace SnapExtract.App.Services;

internal sealed class ClipboardService : IClipboardService
{
    public bool TrySetText(string text)
    {
        try
        {
            // copy: true keeps the text available after the app closes.
            Clipboard.SetDataObject(text, copy: true);
            return true;
        }
        catch (ExternalException)
        {
            // WPF has already retried; another process still holds the clipboard open.
            return false;
        }
    }
}
