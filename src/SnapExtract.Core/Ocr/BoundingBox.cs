namespace SnapExtract.Core.Ocr;

// Pixel coordinates in the page image the engine processed; origin is top-left.
public readonly record struct BoundingBox
{
    public BoundingBox(int x, int y, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);

        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public int X { get; }
    public int Y { get; }
    public int Width { get; }
    public int Height { get; }

    public int Right => X + Width;
    public int Bottom => Y + Height;
    public double CenterX => X + Width / 2.0;
    public double CenterY => Y + Height / 2.0;

    public static BoundingBox FromEdges(int left, int top, int right, int bottom)
        => new(left, top, right - left, bottom - top);

    public BoundingBox Union(BoundingBox other)
        => FromEdges(
            Math.Min(X, other.X),
            Math.Min(Y, other.Y),
            Math.Max(Right, other.Right),
            Math.Max(Bottom, other.Bottom));
}
