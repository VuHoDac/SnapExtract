using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SnapExtract.App.ViewModels;

namespace SnapExtract.App.Views;

// View-only plumbing: drag-drop events, viewport size and Ctrl+wheel are forwarded to the view model.
public partial class WorkspaceView : UserControl
{
    // Keeps a fitted image clear of the scroll viewer edges so fit never triggers scrollbars.
    private const double FitPadding = 16;

    public WorkspaceView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => PushViewportSize();
    }

    private WorkspaceViewModel? ViewModel => DataContext as WorkspaceViewModel;

    private void OnPreviewHostSizeChanged(object sender, SizeChangedEventArgs e) => PushViewportSize();

    private void PushViewportSize()
        => ViewModel?.UpdateViewport(
            Math.Max(0, PreviewHost.ActualWidth - FitPadding),
            Math.Max(0, PreviewHost.ActualHeight - FitPadding));

    // Any file drop is accepted so unsupported files get an explanatory error instead of a silent "no entry" cursor.
    private void OnDragOver(object sender, DragEventArgs e)
    {
        var isFileDrop = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = isFileDrop ? DragDropEffects.Copy : DragDropEffects.None;
        DropHighlight.Visibility = isFileDrop ? Visibility.Visible : Visibility.Collapsed;
        e.Handled = true;
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        DropHighlight.Visibility = Visibility.Collapsed;
        e.Handled = true;
    }

    // async void is confined to this event handler; ImportDroppedFilesAsync reports every failure itself.
    private async void OnDrop(object sender, DragEventArgs e)
    {
        DropHighlight.Visibility = Visibility.Collapsed;
        e.Handled = true;
        if (ViewModel is { } viewModel && e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            await viewModel.ImportDroppedFilesAsync(files);
        }
    }

    // TextBox handles drag events itself and refuses files, so file drops are intercepted before it sees them.
    private void OnEditorPreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            OnDragOver(sender, e);
        }
    }

    private void OnEditorPreviewDragLeave(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            OnDragLeave(sender, e);
        }
    }

    private void OnEditorPreviewDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            OnDrop(sender, e);
        }
    }

    private void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control || ViewModel is not { } viewModel)
        {
            return;
        }

        var command = e.Delta > 0 ? viewModel.ZoomInCommand : viewModel.ZoomOutCommand;
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }

        e.Handled = true;
    }
}
