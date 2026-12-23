using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Documents;

namespace SnapExtract.Application.Import;

// Owns the page source: disposing it releases what the loader holds for rendering further pages.
public sealed class ImportedDocument : IAsyncDisposable
{
    public ImportedDocument(IPageSource pages, PageImage firstPage)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(firstPage);
        Pages = pages;
        FirstPage = firstPage;
    }

    public SourceDocument Document => Pages.Document;

    public IPageSource Pages { get; }

    public PageImage FirstPage { get; }

    public ValueTask DisposeAsync() => Pages.DisposeAsync();
}
