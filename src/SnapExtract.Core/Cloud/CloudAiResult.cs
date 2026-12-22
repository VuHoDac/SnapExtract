using SnapExtract.Core.Ocr;
using SnapExtract.Core.Tables;

namespace SnapExtract.Core.Cloud;

// Provisional shape: revisited when a real provider is chosen (no provider in MVP).
public sealed record CloudAiResult
{
    public CloudAiResult(IEnumerable<OcrPageResult> pages, IEnumerable<ExtractedTable> tables)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(tables);

        Pages = pages.ToArray();
        Tables = tables.ToArray();
    }

    public IReadOnlyList<OcrPageResult> Pages { get; }
    public IReadOnlyList<ExtractedTable> Tables { get; }
}
