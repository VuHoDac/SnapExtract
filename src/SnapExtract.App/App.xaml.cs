using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using SnapExtract.App.Composition;
using SnapExtract.App.Views;

namespace SnapExtract.App;

// Fully qualified base type: inside SnapExtract.App, "Application" resolves to the SnapExtract.Application namespace.
public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;

    // Startup: build DI container (validated) -> resolve shell -> show. No StartupUri so windows come from DI.
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _services = new ServiceCollection()
            .AddSnapExtract()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        var mainWindow = _services.GetRequiredService<MainWindow>();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
