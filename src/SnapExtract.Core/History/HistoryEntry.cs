using SnapExtract.Core.Documents;

namespace SnapExtract.Core.History;

// Summary row for the History list; no recognized text, so listing never loads document content.
public sealed record HistoryEntry
{
    public HistoryEntry(
        Guid documentId,
        string displayName,
        DocumentKind kind,
        int pageCount,
        int tableCount,
        DateTimeOffset processedAtUtc)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("Document id must not be empty.", nameof(documentId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(tableCount);

        DocumentId = documentId;
        DisplayName = displayName;
        Kind = kind;
        PageCount = pageCount;
        TableCount = tableCount;
        ProcessedAtUtc = processedAtUtc.ToUniversalTime();
    }

    public Guid DocumentId { get; }
    public string DisplayName { get; }
    public DocumentKind Kind { get; }
    public int PageCount { get; }
    public int TableCount { get; }
    public DateTimeOffset ProcessedAtUtc { get; }
}
