namespace SnapExtract.Core.Tables;

[Flags]
public enum CellReviewReasons
{
    None = 0,
    LowConfidence = 1,

    // Cell content overlaps more than one detected column.
    SpansColumns = 2,

    // Row produced more fragments than there are columns.
    RowOverflow = 4,

    // Column assignment was a near tie.
    AmbiguousPosition = 8,
}
