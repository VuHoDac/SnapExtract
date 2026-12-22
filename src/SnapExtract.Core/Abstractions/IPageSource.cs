using SnapExtract.Core.Documents;

namespace SnapExtract.Core.Abstractions;

// Pages render on demand so a large PDF is never held in memory as decoded bitmaps all at once.
public interface IPageSource : IAsyncDisposable
{
    SourceDocument Document { get; }

    /// <summary>Renders a 1-based page. <paramref name="dpi"/> applies to vector sources (PDF); raster images keep their native resolution.</summary>
    Task<PageImage> RenderPageAsync(int pageNumber, int dpi, CancellationToken cancellationToken);
}
