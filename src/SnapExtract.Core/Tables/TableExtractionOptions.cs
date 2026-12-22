namespace SnapExtract.Core.Tables;

// Defaults are starting points; Step 7 tunes them against the benchmark corpus.
public sealed record TableExtractionOptions
{
    // Words share a line when their vertical centres differ by less than this fraction of the median word height.
    public double LineTolerance
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 0.5;

    // A horizontal gap wider than this multiple of the median character width starts a new cell fragment.
    public double CellGapFactor
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 1.5;

    // Fraction of lines in which a column position must recur to count as a column.
    public double MinColumnSupport
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1.0);
            field = value;
        }
    } = 0.5;

    // Cells whose lowest word confidence is below this are flagged LowConfidence.
    public float LowConfidenceThreshold
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1f);
            field = value;
        }
    } = 0.6f;
}
