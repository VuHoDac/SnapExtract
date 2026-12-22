namespace SnapExtract.Core.Tables;

// MVP scope: one simple rectangular grid per page; merged or nested cells are not represented.
public sealed record ExtractedTable
{
    public ExtractedTable(int pageNumber, IEnumerable<TableColumn> columns, IEnumerable<TableRow> rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(rows);

        var columnList = columns.ToArray();
        if (columnList.Length == 0)
        {
            throw new ArgumentException("A table needs at least one column.", nameof(columns));
        }

        for (var i = 0; i < columnList.Length; i++)
        {
            if (columnList[i] is null || columnList[i].Index != i)
            {
                throw new ArgumentException($"Column {i} must be non-null with Index {i}.", nameof(columns));
            }
        }

        var rowList = rows.ToArray();
        for (var i = 0; i < rowList.Length; i++)
        {
            if (rowList[i] is null || rowList[i].Index != i)
            {
                throw new ArgumentException($"Row {i} must be non-null with Index {i}.", nameof(rows));
            }

            if (rowList[i].Cells.Count != columnList.Length)
            {
                throw new ArgumentException($"Row {i} has {rowList[i].Cells.Count} cells; expected {columnList.Length}.", nameof(rows));
            }
        }

        PageNumber = pageNumber;
        Columns = columnList;
        Rows = rowList;
    }

    public int PageNumber { get; }
    public IReadOnlyList<TableColumn> Columns { get; }
    public IReadOnlyList<TableRow> Rows { get; }

    public int CellsNeedingReview => Rows.Sum(r => r.Cells.Count(c => c.NeedsReview));

    public TableCell GetCell(int rowIndex, int columnIndex) => Rows[rowIndex].Cells[columnIndex];

    // Tables are immutable; edits produce a new table so history snapshots stay consistent.
    public ExtractedTable WithCell(TableCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cell.RowIndex, Rows.Count);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cell.ColumnIndex, Columns.Count);

        var row = Rows[cell.RowIndex];
        var cells = row.Cells.ToArray();
        cells[cell.ColumnIndex] = cell;

        var rows = Rows.ToArray();
        rows[cell.RowIndex] = new TableRow(row.Index, row.Top, row.Bottom, cells);
        return new ExtractedTable(PageNumber, Columns, rows);
    }
}
