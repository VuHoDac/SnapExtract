using Microsoft.Extensions.DependencyInjection;
using SnapExtract.App.Services;
using SnapExtract.App.ViewModels;
using SnapExtract.App.Views;
using SnapExtract.Application.Import;
using SnapExtract.Core.Abstractions;
using SnapExtract.Infrastructure.Imaging;

namespace SnapExtract.App.Composition;

public static class ServiceRegistration
{
    /// <summary>Registers all SnapExtract services, view models and windows.</summary>
    public static IServiceCollection AddSnapExtract(this IServiceCollection services)
    {
        // Import: loaders are resolved as IEnumerable<IDocumentLoader>, so the PDF loader can be added alongside later.
        services.AddSingleton(new ImageImportLimits());
        services.AddSingleton<IDocumentLoader, WicImageLoader>();
        services.AddSingleton<IDocumentImportService, DocumentImportService>();

        services.AddSingleton<IFilePickerService, FilePickerService>();
        services.AddSingleton<WorkspaceViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
