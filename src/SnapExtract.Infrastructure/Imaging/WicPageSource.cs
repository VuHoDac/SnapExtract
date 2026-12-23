using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Documents;

namespace SnapExtract.Infrastructure.Imaging;

// Holds the encoded bytes read at open time so every frame decodes from the same content the hash was taken from.
internal sealed class WicPageSource(SourceDocument document, byte[] encoded, ImageImportLimits limits) : IPageSource
{
    private byte[]? _encoded = encoded;

    public SourceDocument Document { get; } = document;

    public Task<PageImage> RenderPageAsync(int pageNumber, int dpi, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pageNumber, Document.PageCount);
        var bytes = _encoded;
        ObjectDisposedException.ThrowIf(bytes is null, this);

        return Task.Run(() => WicDecoder.Decode(bytes, pageNumber, Document.DisplayName, limits), cancellationToken);
    }

    public ValueTask DisposeAsync()
    {
        _encoded = null;
        return ValueTask.CompletedTask;
    }
}
