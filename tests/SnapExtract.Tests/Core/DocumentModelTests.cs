using SnapExtract.Core.Cloud;
using SnapExtract.Core.Documents;
using SnapExtract.Core.Ocr;
using Xunit;

namespace SnapExtract.Tests.Core;

public class DocumentModelTests
{
    private static SourceDocument Document(int pageCount = 2)
        => new(Guid.NewGuid(), "invoice.png", DocumentKind.Image, pageCount, null);

    private static PageImage Page(int pageNumber = 1)
        => new(pageNumber, 4, 2, 4, PagePixelFormat.Gray8, 300, new byte[8]);

    [Fact]
    public void PageImage_RejectsBufferSmallerThanStrideTimesHeight()
    {
        Assert.Throws<ArgumentException>(() => new PageImage(1, 4, 2, 16, PagePixelFormat.Bgra32, 300, new byte[31]));
    }

    [Fact]
    public void PageImage_RejectsStrideSmallerThanRow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageImage(1, 4, 2, 15, PagePixelFormat.Bgra32, 300, new byte[64]));
    }

    [Fact]
    public void SourceDocument_NormalizesHashToLowercase()
    {
        var hash = new string('A', 64);
        var document = new SourceDocument(Guid.NewGuid(), "a.pdf", DocumentKind.Pdf, 1, hash);

        Assert.Equal(new string('a', 64), document.ContentSha256);
    }

    [Fact]
    public void SourceDocument_RejectsMalformedHash()
    {
        Assert.Throws<ArgumentException>(() => new SourceDocument(Guid.NewGuid(), "a.pdf", DocumentKind.Pdf, 1, "abc"));
    }

    [Fact]
    public void OcrDocumentResult_RejectsPageBeyondDocument()
    {
        var engine = new OcrEngineInfo("Fake", "1", true, true, [OcrLanguage.English]);
        var page3 = new OcrPageResult(3, 10, 10, [], engine, [OcrLanguage.English]);

        Assert.Throws<ArgumentException>(() => new OcrDocumentResult(Document(pageCount: 2), [page3]));
    }

    [Fact]
    public void CloudAiRequest_RequiresConsentForSameDocument()
    {
        var consent = new CloudConsent("Provider", Guid.NewGuid(), 1, DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => new CloudAiRequest(consent, Document(), [Page()]));
    }

    [Fact]
    public void CloudAiRequest_RejectsMorePagesThanConsented()
    {
        var document = Document();
        var consent = new CloudConsent("Provider", document.Id, 1, DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => new CloudAiRequest(consent, document, [Page(1), Page(2)]));
    }
}
