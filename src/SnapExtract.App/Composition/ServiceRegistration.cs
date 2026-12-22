using Microsoft.Extensions.DependencyInjection;
using SnapExtract.App.ViewModels;
using SnapExtract.App.Views;

namespace SnapExtract.App.Composition;

public static class ServiceRegistration
{
    /// <summary>Registers all SnapExtract services, view models and windows.</summary>
    public static IServiceCollection AddSnapExtract(this IServiceCollection services)
    {
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
