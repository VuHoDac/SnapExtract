using SnapExtract.Core.Ocr;

namespace SnapExtract.Core.Tables;

public sealed record TableCell
{
    public TableCell(
        int rowIndex,
        int columnIndex,
        string text,
        BoundingBox? bounds,
        Confidence? confidence,
        CellReviewReasons reviewReasons,
        bool isUserEdited = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(columnIndex);
        ArgumentNullException.ThrowIfNull(text);

        RowIndex = rowIndex;
        ColumnIndex = columnIndex;
        Text = text;
        Bounds = bounds;
        Confidence = confidence;
        ReviewReasons = reviewReasons;
        IsUserEdited = isUserEdited;
    }

    public int RowIndex { get; }
    public int ColumnIndex { get; }

    // Empty string for an empty cell.
    public string Text { get; }

    // Null for empty cells.
    public BoundingBox? Bounds { get; }

    // Lowest word confidence in the cell: one doubtful word makes the whole cell doubtful.
    public Confidence? Confidence { get; }

    public CellReviewReasons ReviewReasons { get; }
    public bool IsUserEdited { get; }

    public bool NeedsReview => ReviewReasons != CellReviewReasons.None;

    // A user edit is an explicit review, so review reasons are cleared; OCR confidence is kept for history.
    public TableCell WithUserText(string text)
        => new(RowIndex, ColumnIndex, text, Bounds, Confidence, CellReviewReasons.None, isUserEdited: true);
}
