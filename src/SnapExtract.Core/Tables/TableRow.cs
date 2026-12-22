namespace SnapExtract.Core.Tables;

public sealed record TableRow
{
    public TableRow(int index, int top, int bottom, IEnumerable<TableCell> cells)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfNegative(top);
        ArgumentOutOfRangeException.ThrowIfLessThan(bottom, top);
        ArgumentNullException.ThrowIfNull(cells);

        var cellList = cells.ToArray();
        for (var i = 0; i < cellList.Length; i++)
        {
            if (cellList[i] is null || cellList[i].RowIndex != index || cellList[i].ColumnIndex != i)
            {
                throw new ArgumentException($"Cell {i} must be non-null with RowIndex {index} and ColumnIndex {i}.", nameof(cells));
            }
        }

        Index = index;
        Top = top;
        Bottom = bottom;
        Cells = cellList;
    }

    public int Index { get; }

    // Vertical extent in page-image pixels.
    public int Top { get; }
    public int Bottom { get; }

    // One cell per column, in column order (empty cells included).
    public IReadOnlyList<TableCell> Cells { get; }
}
