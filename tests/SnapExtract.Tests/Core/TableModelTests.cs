using SnapExtract.Core.Ocr;
using SnapExtract.Core.Tables;
using Xunit;

namespace SnapExtract.Tests.Core;

public class TableModelTests
{
    private static TableCell Cell(int row, int col, string text = "x", CellReviewReasons reasons = CellReviewReasons.None)
        => new(row, col, text, null, null, reasons);

    private static ExtractedTable TwoByTwo()
        => new(
            1,
            [new TableColumn(0, "Column 1", 0, 100), new TableColumn(1, "Column 2", 100, 200)],
            [
                new TableRow(0, 0, 20, [Cell(0, 0), Cell(0, 1, reasons: CellReviewReasons.LowConfidence)]),
                new TableRow(1, 20, 40, [Cell(1, 0), Cell(1, 1)]),
            ]);

    [Fact]
    public void Table_RejectsRowWithWrongCellCount()
    {
        Assert.Throws<ArgumentException>(() => new ExtractedTable(
            1,
            [new TableColumn(0, "A", 0, 10), new TableColumn(1, "B", 10, 20)],
            [new TableRow(0, 0, 10, [Cell(0, 0)])]));
    }

    [Fact]
    public void Row_RejectsCellsOutOfColumnOrder()
    {
        Assert.Throws<ArgumentException>(() => new TableRow(0, 0, 10, [Cell(0, 1), Cell(0, 0)]));
    }

    [Fact]
    public void Table_CountsCellsNeedingReview()
    {
        Assert.Equal(1, TwoByTwo().CellsNeedingReview);
    }

    [Fact]
    public void WithUserText_MarksEditedAndClearsReview_KeepsConfidence()
    {
        var cell = new TableCell(0, 0, "1O0", null, new Confidence(0.2f), CellReviewReasons.LowConfidence);

        var edited = cell.WithUserText("100");

        Assert.Equal("100", edited.Text);
        Assert.True(edited.IsUserEdited);
        Assert.False(edited.NeedsReview);
        Assert.Equal(cell.Confidence, edited.Confidence);
    }

    [Fact]
    public void WithCell_ReturnsNewTableAndLeavesOriginalUnchanged()
    {
        var original = TwoByTwo();

        var updated = original.WithCell(original.GetCell(0, 1).WithUserText("edited"));

        Assert.Equal("edited", updated.GetCell(0, 1).Text);
        Assert.Equal("x", original.GetCell(0, 1).Text);
        Assert.Equal(0, updated.CellsNeedingReview);
    }

    [Fact]
    public void ExtractionOptions_RejectInvalidThreshold()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TableExtractionOptions { LowConfidenceThreshold = 1.5f });
    }
}
