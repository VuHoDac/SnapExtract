using System.Text;

namespace SnapExtract.Core.Ocr;

public sealed record OcrPageResult
{
    public OcrPageResult(
        int pageNumber,
        int imageWidth,
        int imageHeight,
        IEnumerable<OcrWord> words,
        OcrEngineInfo engine,
        IEnumerable<OcrLanguage> languages)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageHeight);
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(languages);

        var wordList = words.ToArray();
        if (wordList.Any(w => w is null))
        {
            throw new ArgumentException("Words must not contain null.", nameof(words));
        }

        PageNumber = pageNumber;
        ImageWidth = imageWidth;
        ImageHeight = imageHeight;
        Words = wordList
            .OrderBy(w => w.BlockIndex)
            .ThenBy(w => w.LineIndex)
            .ThenBy(w => w.IndexInLine)
            .ToArray();
        Engine = engine;
        Languages = languages.ToArray();
    }

    // 1-based.
    public int PageNumber { get; }

    // Coordinate space of all word bounding boxes.
    public int ImageWidth { get; }
    public int ImageHeight { get; }

    // Reading order: block -> line -> word.
    public IReadOnlyList<OcrWord> Words { get; }

    public OcrEngineInfo Engine { get; }
    public IReadOnlyList<OcrLanguage> Languages { get; }

    // Mean over words that carry a confidence; null if none do.
    public float? MeanConfidence
    {
        get
        {
            var scored = Words.Where(w => w.Confidence.HasValue).Select(w => w.Confidence!.Value.Value).ToArray();
            return scored.Length == 0 ? null : scored.Average();
        }
    }

    // Words joined by space, lines by '\n', blocks by a blank line; uses LF so output is identical on every OS.
    public string ToPlainText()
    {
        var builder = new StringBuilder();
        OcrWord? previous = null;

        foreach (var word in Words)
        {
            if (previous is not null)
            {
                if (word.BlockIndex != previous.BlockIndex)
                {
                    builder.Append("\n\n");
                }
                else if (word.LineIndex != previous.LineIndex)
                {
                    builder.Append('\n');
                }
                else
                {
                    builder.Append(' ');
                }
            }

            builder.Append(word.Text);
            previous = word;
        }

        return builder.ToString();
    }
}
