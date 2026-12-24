using System.Text;
using SnapExtract.Core.Ocr;
using SnapExtract.Infrastructure.Ocr;
using Xunit;

namespace SnapExtract.Infrastructure.Tests.Ocr;

// Synthetic iterator output only; no native engine is involved.
public sealed class TesseractResultMapperTests
{
    private static readonly OcrEngineInfo Engine = new("Tesseract", "test", true, true, [OcrLanguage.Vietnamese]);

    [Fact]
    public void Bounds_ConvertFromEdgesToPositionAndSize()
    {
        var box = TesseractResultMapper.MapBounds(new RawBox(10, 20, 55, 38), 100, 100);

        Assert.Equal(new BoundingBox(10, 20, 45, 18), box);
    }

    [Fact]
    public void Bounds_AreClampedToTheImage()
    {
        var box = TesseractResultMapper.MapBounds(new RawBox(-5, -3, 120, 90), 100, 80);

        Assert.Equal(BoundingBox.FromEdges(0, 0, 100, 80), box);
    }

    [Fact]
    public void Bounds_InvertedOrOutsideBecomeEmptyNotNegative()
    {
        Assert.Equal(new BoundingBox(30, 40, 0, 0), TesseractResultMapper.MapBounds(new RawBox(30, 40, 10, 20), 100, 100));
        Assert.Equal(new BoundingBox(100, 100, 0, 0), TesseractResultMapper.MapBounds(new RawBox(150, 150, 170, 160), 100, 100));
    }

    [Fact]
    public void Bounds_MissingBoxBecomesEmptyBoxAtOrigin()
        => Assert.Equal(new BoundingBox(0, 0, 0, 0), TesseractResultMapper.MapBounds(null, 100, 100));

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(100f, 1f)]
    [InlineData(87.5f, 0.875f)]
    [InlineData(100.4f, 1f)]
    public void Confidence_IsNormalizedToUnitRange(float percentage, float expected)
    {
        var confidence = TesseractResultMapper.MapConfidence(percentage);

        Assert.True(confidence.HasValue);
        Assert.Equal(expected, confidence.GetValueOrDefault().Value, 0.0001f);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void Confidence_UnreportedBecomesNull(float percentage)
        => Assert.Null(TesseractResultMapper.MapConfidence(percentage));

    [Fact]
    public void Text_DecomposedVietnameseIsNormalizedToNfc()
    {
        // "Tiếng Việt" written with combining marks (e + circumflex + acute, e + dot below + circumflex).
        const string decomposed = "Tie\u0302\u0301ng Vie\u0323\u0302t";

        var text = TesseractResultMapper.NormalizeText(decomposed);

        Assert.Equal("Ti\u1EBFng Vi\u1EC7t", text);
        Assert.True(text!.IsNormalized(NormalizationForm.FormC));
    }

    [Fact]
    public void Text_AlreadyNfcIsUnchangedAndTrimmed()
        => Assert.Equal("Đồng", TesseractResultMapper.NormalizeText(" Đồng\n"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n\t")]
    public void Text_BlankBecomesNull(string? text)
        => Assert.Null(TesseractResultMapper.NormalizeText(text));

    [Fact]
    public void Text_InvalidUtf16IsKeptRatherThanDropped()
        => Assert.Equal("a\uD800b", TesseractResultMapper.NormalizeText("a\uD800b"));

    [Fact]
    public void Words_KeepReadingOrderAndRenumberIndicesDensely()
    {
        RawOcrWord[] raw =
        [
            Word("Hóa", block: 0, line: 0),
            Word("đơn", block: 0, line: 0),
            Word("   ", block: 0, line: 1),
            Word("Số", block: 0, line: 2),
            Word("12", block: 0, line: 2),
            Word(null, block: 1, line: 3),
            Word("Tổng", block: 2, line: 4),
        ];

        var words = TesseractResultMapper.MapWords(raw, 200, 100);

        Assert.Equal(new[] { "Hóa", "đơn", "Số", "12", "Tổng" }, words.Select(w => w.Text).ToArray());
        Assert.Equal(new[] { 0, 0, 0, 0, 1 }, words.Select(w => w.BlockIndex).ToArray());
        Assert.Equal(new[] { 0, 0, 1, 1, 2 }, words.Select(w => w.LineIndex).ToArray());
        Assert.Equal(new[] { 0, 1, 0, 1, 0 }, words.Select(w => w.IndexInLine).ToArray());
    }

    [Fact]
    public void PageResult_CarriesPageImageSizeEngineAndLanguages()
    {
        RawOcrWord[] raw =
        [
            new("Xin", new RawBox(1, 2, 11, 12), 96f, 0, 0),
            new("chào", new RawBox(14, 2, 40, 12), 90f, 0, 0),
            new("2026", null, -1f, 0, 1),
            new("Hết", new RawBox(1, 40, 20, 50), 50f, 1, 2),
        ];

        var page = TesseractResultMapper.ToPageResult(3, 120, 60, raw, Engine, [OcrLanguage.Vietnamese]);

        Assert.Equal(3, page.PageNumber);
        Assert.Equal(120, page.ImageWidth);
        Assert.Equal(60, page.ImageHeight);
        Assert.Same(Engine, page.Engine);
        Assert.Equal(new[] { OcrLanguage.Vietnamese }, page.Languages.ToArray());
        Assert.Equal("Xin chào\n2026\n\nHết", page.ToPlainText());
        Assert.Equal(new BoundingBox(14, 2, 26, 10), page.Words[1].Bounds);
        Assert.Null(page.Words[2].Confidence);
        Assert.True(page.MeanConfidence.HasValue);
        Assert.Equal((0.96f + 0.90f + 0.50f) / 3f, page.MeanConfidence.GetValueOrDefault(), 0.0001f);
    }

    [Fact]
    public void PageResult_EmptyEngineOutputGivesEmptyPage()
    {
        var page = TesseractResultMapper.ToPageResult(1, 50, 50, [], Engine, [OcrLanguage.Vietnamese]);

        Assert.Empty(page.Words);
        Assert.Equal(string.Empty, page.ToPlainText());
        Assert.Null(page.MeanConfidence);
    }

    [Fact]
    public void PageResult_OnlyBlankWordsGivesEmptyPage()
    {
        var page = TesseractResultMapper.ToPageResult(1, 50, 50, [Word(" ", 0, 0), Word(null, 0, 1)], Engine, [OcrLanguage.English]);

        Assert.Empty(page.Words);
    }

    private static RawOcrWord Word(string? text, int block, int line)
        => new(text, new RawBox(0, 0, 10, 10), 80f, block, line);
}
