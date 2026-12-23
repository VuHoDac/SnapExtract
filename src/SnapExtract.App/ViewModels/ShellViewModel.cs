using CommunityToolkit.Mvvm.ComponentModel;

namespace SnapExtract.App.ViewModels;

public sealed class ShellViewModel : ObservableObject
{
    public ShellViewModel(WorkspaceViewModel workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        Workspace = workspace;
    }

    public string Title => "SnapExtract";

    public WorkspaceViewModel Workspace { get; }
}
