using SnapExtract.Application.Errors;
using SnapExtract.Core.Abstractions;

namespace SnapExtract.Application.Import;

public sealed class DocumentImportService : IDocumentImportService
{
    // Raster sources ignore the render DPI (IPageSource contract); passed only because the contract requires a value.
    private const int RasterRenderDpi = 300;

    private readonly IDocumentLoader[] _loaders;

    public DocumentImportService(IEnumerable<IDocumentLoader> loaders)
    {
        ArgumentNullException.ThrowIfNull(loaders);
        _loaders = loaders.ToArray();
    }

    public IReadOnlyList<string> SupportedImageExtensions => ImageFormats.Extensions;

    public bool CanImport(string filePath) => ImageFormats.IsSupported(filePath) && FindLoader(filePath) is not null;

    public async Task<ImportedDocument> ImportImageAsync(string filePath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!ImageFormats.IsSupported(filePath) || FindLoader(filePath) is not { } loader)
        {
            throw ImportErrors.Unsupported(DisplayName(filePath));
        }

        var pages = await loader.OpenAsync(filePath, cancellationToken).ConfigureAwait(false);
        try
        {
            var firstPage = await pages.RenderPageAsync(1, RasterRenderDpi, cancellationToken).ConfigureAwait(false);
            return new ImportedDocument(pages, firstPage);
        }
        catch
        {
            await pages.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private IDocumentLoader? FindLoader(string filePath) => _loaders.FirstOrDefault(l => l.CanLoad(filePath));

    private static string DisplayName(string filePath)
    {
        var name = Path.GetFileName(filePath);
        return string.IsNullOrWhiteSpace(name) ? "The selected item" : name;
    }
}
