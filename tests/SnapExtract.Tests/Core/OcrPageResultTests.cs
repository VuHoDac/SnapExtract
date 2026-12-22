using SnapExtract.Core.Ocr;
using Xunit;

namespace SnapExtract.Tests.Core;

public class OcrPageResultTests
{
    private static readonly OcrEngineInfo Engine = new("FakeEngine", "1.0", true, true, [OcrLanguage.English]);

    private static OcrWord Word(string text, int block, int line, int index, float? confidence = 0.9f)
        => new(text, new BoundingBox(index * 50, line * 20, 40, 15), confidence is null ? (Confidence?)null : new Confidence(confidence.Value), block, line, index);

    [Fact]
    public void Words_AreOrderedByBlockLineAndIndex()
    {
        var page = new OcrPageResult(1, 1000, 1000, [Word("b", 0, 0, 1), Word("c", 0, 1, 0), Word("a", 0, 0, 0)], Engine, [OcrLanguage.English]);

        Assert.Equal(new[] { "a", "b", "c" }, page.Words.Select(w => w.Text));
    }

    [Fact]
    public void ToPlainText_SeparatesWordsLinesAndBlocks()
    {
        var page = new OcrPageResult(
            1, 1000, 1000,
            [Word("Invoice", 0, 0, 0), Word("No", 0, 0, 1), Word("Total", 0, 1, 0), Word("Thành", 1, 2, 0), Word("tiền", 1, 2, 1)],
            Engine,
            [OcrLanguage.English, OcrLanguage.Vietnamese]);

        Assert.Equal("Invoice No\nTotal\n\nThành tiền", page.ToPlainText());
    }

    [Fact]
    public void MeanConfidence_IgnoresWordsWithoutConfidence()
    {
        var page = new OcrPageResult(1, 1000, 1000, [Word("a", 0, 0, 0, 0.5f), Word("b", 0, 0, 1, 1.0f), Word("c", 0, 0, 2, null)], Engine, [OcrLanguage.English]);

        Assert.Equal(0.75f, page.MeanConfidence!.Value, 5);
    }

    [Fact]
    public void MeanConfidence_IsNullWhenEngineGivesNoConfidence()
    {
        var page = new OcrPageResult(1, 1000, 1000, [Word("a", 0, 0, 0, null)], Engine, [OcrLanguage.English]);

        Assert.Null(page.MeanConfidence);
    }

    [Fact]
    public void Word_KeepsTextExactlyAsRecognized()
    {
        // Low-confidence text must not be corrected by the domain model.
        var word = new OcrWord("1O0", new BoundingBox(0, 0, 10, 10), new Confidence(0.1f), 0, 0, 0);

        Assert.Equal("1O0", word.Text);
    }

    [Fact]
    public void EngineInfo_SupportsAll_ChecksInstalledLanguages()
    {
        Assert.True(Engine.SupportsAll([OcrLanguage.English]));
        Assert.False(Engine.SupportsAll([OcrLanguage.English, OcrLanguage.Vietnamese]));
    }
}
