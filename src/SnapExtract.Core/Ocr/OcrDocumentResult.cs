using SnapExtract.Core.Documents;

namespace SnapExtract.Core.Ocr;

public sealed record OcrDocumentResult
{
    public OcrDocumentResult(SourceDocument document, IEnumerable<OcrPageResult> pages)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(pages);

        var pageList = pages.ToArray();
        if (pageList.Any(p => p is null))
        {
            throw new ArgumentException("Pages must not contain null.", nameof(pages));
        }

        if (pageList.Any(p => p.PageNumber > document.PageCount))
        {
            throw new ArgumentException("A page number exceeds the document's page count.", nameof(pages));
        }

        if (pageList.Select(p => p.PageNumber).Distinct().Count() != pageList.Length)
        {
            throw new ArgumentException("Page numbers must be unique.", nameof(pages));
        }

        Document = document;
        Pages = pageList.OrderBy(p => p.PageNumber).ToArray();
    }

    public SourceDocument Document { get; }

    // May be a subset of the document's pages (user can OCR selected pages only).
    public IReadOnlyList<OcrPageResult> Pages { get; }
}
