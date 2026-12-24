using Microsoft.Extensions.DependencyInjection;
using SnapExtract.App.Services;
using SnapExtract.App.ViewModels;
using SnapExtract.App.Views;
using SnapExtract.Application.Export;
using SnapExtract.Application.Import;
using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Settings;
using SnapExtract.Infrastructure.Imaging;
using SnapExtract.Infrastructure.Ocr;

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

        // OCR: provisional Tesseract adapter; it starts lazily, so missing models surface as OcrEngineException on first use, not at startup.
        services.AddSingleton(new TesseractOcrOptions());
        services.AddSingleton<IOcrEngine, TesseractOcrEngine>();

        // Built-in defaults until settings persistence (ISettingsStore) exists.
        services.AddSingleton(new AppSettings());

        services.AddSingleton<IFilePickerService, FilePickerService>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IConfirmationService, ConfirmationService>();
        services.AddSingleton<TextFileExporter>();
        services.AddSingleton<TextResultViewModel>();
        services.AddSingleton<WorkspaceViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
