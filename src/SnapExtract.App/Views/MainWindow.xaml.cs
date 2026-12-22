using System.Windows;
using SnapExtract.App.ViewModels;

namespace SnapExtract.App.Views;

public partial class MainWindow : Window
{
    public MainWindow(ShellViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
