namespace SnapExtract.Core.Ocr;

// Indices are page-scoped: BlockIndex and LineIndex count from 0 across the page, IndexInLine within its line.
public sealed record OcrWord
{
    public OcrWord(string text, BoundingBox bounds, Confidence? confidence, int blockIndex, int lineIndex, int indexInLine)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentOutOfRangeException.ThrowIfNegative(blockIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(lineIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(indexInLine);

        Text = text;
        Bounds = bounds;
        Confidence = confidence;
        BlockIndex = blockIndex;
        LineIndex = lineIndex;
        IndexInLine = indexInLine;
    }

    // Exactly as recognized (NFC-normalized by the adapter); never auto-corrected.
    public string Text { get; }

    public BoundingBox Bounds { get; }

    // Null when the engine reports no per-word confidence; never replaced by an estimate.
    public Confidence? Confidence { get; }

    public int BlockIndex { get; }
    public int LineIndex { get; }
    public int IndexInLine { get; }
}
