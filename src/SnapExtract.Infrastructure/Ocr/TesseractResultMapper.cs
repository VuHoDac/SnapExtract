using System.Text;
using SnapExtract.Core.Ocr;

namespace SnapExtract.Infrastructure.Ocr;

// Tesseract word box: left/top inclusive, right/bottom exclusive, in processed-image pixels.
internal readonly record struct RawBox(int Left, int Top, int Right, int Bottom);

// One word as read from the result iterator; ordinals are the engine's page-scoped block/line counters.
internal readonly record struct RawOcrWord(string? Text, RawBox? Box, float ConfidencePercent, int BlockOrdinal, int LineOrdinal);

// Native-free mapping of iterator output to Core types, so it is unit-testable without the Tesseract binaries.
internal static class TesseractResultMapper
{
    public static OcrPageResult ToPageResult(
        int pageNumber,
        int imageWidth,
        int imageHeight,
        IEnumerable<RawOcrWord> words,
        OcrEngineInfo engine,
        IReadOnlyList<OcrLanguage> languages)
        => new(pageNumber, imageWidth, imageHeight, MapWords(words, imageWidth, imageHeight), engine, languages);

    // Blank words are dropped; block/line indices are renumbered densely so dropped words leave no gaps.
    public static IReadOnlyList<OcrWord> MapWords(IEnumerable<RawOcrWord> words, int imageWidth, int imageHeight)
    {
        ArgumentNullException.ThrowIfNull(words);

        var result = new List<OcrWord>();
        int block = -1, line = -1, indexInLine = 0;
        int? lastBlockOrdinal = null, lastLineOrdinal = null;

        foreach (var raw in words)
        {
            var text = NormalizeText(raw.Text);
            if (text is null)
            {
                continue;
            }

            var newBlock = raw.BlockOrdinal != lastBlockOrdinal;
            if (newBlock)
            {
                block++;
                lastBlockOrdinal = raw.BlockOrdinal;
            }

            if (newBlock || raw.LineOrdinal != lastLineOrdinal)
            {
                line++;
                indexInLine = 0;
                lastLineOrdinal = raw.LineOrdinal;
            }

            result.Add(new OcrWord(
                text,
                MapBounds(raw.Box, imageWidth, imageHeight),
                MapConfidence(raw.ConfidencePercent),
                block,
                line,
                indexInLine++));
        }

        return result;
    }

    // Clamped to the image; a missing box becomes an empty box at the origin because OcrWord requires one and text must not be dropped.
    public static BoundingBox MapBounds(RawBox? box, int imageWidth, int imageHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageHeight);

        if (box is not { } b)
        {
            return new BoundingBox(0, 0, 0, 0);
        }

        var left = Math.Clamp(b.Left, 0, imageWidth);
        var top = Math.Clamp(b.Top, 0, imageHeight);
        var right = Math.Clamp(b.Right, left, imageWidth);
        var bottom = Math.Clamp(b.Bottom, top, imageHeight);
        return BoundingBox.FromEdges(left, top, right, bottom);
    }

    // Tesseract reports 0–100 and a negative value when it has no score; that becomes null, never an estimate.
    public static Confidence? MapConfidence(float percentage)
        => float.IsNaN(percentage) || percentage < 0f ? null : Confidence.FromPercentage(percentage);

    // NFC so precomposed and combining-mark Vietnamese compare equal downstream; null when nothing printable remains.
    public static string? NormalizeText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var trimmed = text.Trim();
        try
        {
            return trimmed.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // Invalid UTF-16 (lone surrogate) cannot be normalized; keep it exactly as recognized rather than lose the word.
            return trimmed;
        }
    }
}
