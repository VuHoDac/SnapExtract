namespace SnapExtract.Core.Cloud;

// Proof of explicit, per-document user consent; created only by the Application consent flow, never persisted or reused.
public sealed record CloudConsent
{
    public CloudConsent(string providerName, Guid documentId, int pageCount, DateTimeOffset grantedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerName);
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("Document id must not be empty.", nameof(documentId));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(pageCount, 1);

        ProviderName = providerName;
        DocumentId = documentId;
        PageCount = pageCount;
        GrantedAtUtc = grantedAtUtc.ToUniversalTime();
    }

    public string ProviderName { get; }
    public Guid DocumentId { get; }

    // Upper bound on pages the user agreed to send.
    public int PageCount { get; }

    public DateTimeOffset GrantedAtUtc { get; }
}
