namespace SnapExtract.Core.Documents;

// Metadata only: original document bytes and full file paths are never kept in the domain or the database.
public sealed record SourceDocument
{
    public SourceDocument(Guid id, string displayName, DocumentKind kind, int pageCount, string? contentSha256)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Document id must not be empty.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageCount, 1);

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown document kind.");
        }

        if (contentSha256 is not null)
        {
            contentSha256 = contentSha256.ToLowerInvariant();
            if (contentSha256.Length != 64 || !contentSha256.All(char.IsAsciiHexDigitLower))
            {
                throw new ArgumentException("SHA-256 must be 64 hex characters.", nameof(contentSha256));
            }
        }

        Id = id;
        DisplayName = displayName;
        Kind = kind;
        PageCount = pageCount;
        ContentSha256 = contentSha256;
    }

    public Guid Id { get; }

    // File name without directory.
    public string DisplayName { get; }

    public DocumentKind Kind { get; }
    public int PageCount { get; }

    // Used to recognise re-imports of the same file; null when no stable source bytes exist.
    public string? ContentSha256 { get; }
}
