using SnapExtract.Core.Ocr;
using SnapExtract.Core.Tables;

namespace SnapExtract.Core.Abstractions;

public interface ITableExtractionService
{
    /// <summary>Detects one simple grid from word positions; returns null when no consistent columns are found.</summary>
    ExtractedTable? Extract(OcrPageResult page, TableExtractionOptions options);
}
