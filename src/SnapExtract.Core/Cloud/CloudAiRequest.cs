using SnapExtract.Core.Documents;

namespace SnapExtract.Core.Cloud;

// Consent is mandatory and must match the document and page count, so a request cannot exist without it.
public sealed class CloudAiRequest
{
    public CloudAiRequest(CloudConsent consent, SourceDocument document, IEnumerable<PageImage> pages)
    {
        ArgumentNullException.ThrowIfNull(consent);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(pages);

        if (consent.DocumentId != document.Id)
        {
            throw new ArgumentException("Consent was granted for a different document.", nameof(consent));
        }

        var pageList = pages.ToArray();
        if (pageList.Length == 0 || pageList.Any(p => p is null))
        {
            throw new ArgumentException("At least one non-null page is required.", nameof(pages));
        }

        if (pageList.Length > consent.PageCount)
        {
            throw new ArgumentException("More pages than the user consented to send.", nameof(pages));
        }

        Consent = consent;
        Document = document;
        Pages = pageList;
    }

    public CloudConsent Consent { get; }
    public SourceDocument Document { get; }
    public IReadOnlyList<PageImage> Pages { get; }
}
