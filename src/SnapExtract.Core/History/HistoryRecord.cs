using SnapExtract.Core.Ocr;
using SnapExtract.Core.Tables;

namespace SnapExtract.Core.History;

public sealed record HistoryRecord
{
    public HistoryRecord(HistoryEntry entry, OcrDocumentResult ocr, IEnumerable<ExtractedTable> tables)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(ocr);
        ArgumentNullException.ThrowIfNull(tables);

        if (entry.DocumentId != ocr.Document.Id)
        {
            throw new ArgumentException("Entry and OCR result belong to different documents.", nameof(ocr));
        }

        var tableList = tables.ToArray();
        if (tableList.Any(t => t is null))
        {
            throw new ArgumentException("Tables must not contain null.", nameof(tables));
        }

        if (tableList.Length != entry.TableCount)
        {
            throw new ArgumentException("Entry.TableCount does not match the number of tables.", nameof(tables));
        }

        Entry = entry;
        Ocr = ocr;
        Tables = tableList;
    }

    public HistoryEntry Entry { get; }
    public OcrDocumentResult Ocr { get; }
    public IReadOnlyList<ExtractedTable> Tables { get; }
}
