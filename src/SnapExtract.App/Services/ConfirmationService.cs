using System.Windows;

namespace SnapExtract.App.Services;

internal sealed class ConfirmationService : IConfirmationService
{
    public bool Confirm(string title, string message)
    {
        // "No" is the default button so a stray Enter never discards the user's work.
        var owner = System.Windows.Application.Current?.MainWindow;
        var answer = owner is null
            ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            : MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        return answer == MessageBoxResult.Yes;
    }
}
