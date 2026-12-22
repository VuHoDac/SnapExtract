namespace SnapExtract.Core.Export;

public sealed record TableExportOptions
{
    // Quote and line-break characters would make CSV ambiguous.
    public char CsvDelimiter
    {
        get;
        init
        {
            if (value is '"' or '\r' or '\n')
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Delimiter must not be a quote or line break.");
            }

            field = value;
        }
    } = ',';

    // XLSX only: visually mark cells that still need review.
    public bool HighlightCellsNeedingReview { get; init; } = true;
}
