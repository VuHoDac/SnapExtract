namespace SnapExtract.Core.Tables;

public sealed record TableColumn
{
    public TableColumn(int index, string name, int left, int right)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegative(left);
        ArgumentOutOfRangeException.ThrowIfLessThan(right, left);

        Index = index;
        Name = name;
        Left = left;
        Right = right;
    }

    public int Index { get; }
    public string Name { get; }

    // Horizontal extent in page-image pixels.
    public int Left { get; }
    public int Right { get; }
}
