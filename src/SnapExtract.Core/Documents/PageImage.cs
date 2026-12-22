namespace SnapExtract.Core.Documents;

// Decoded pixels only: engines never receive encoded user files, which keeps old native image decoders off untrusted input.
public sealed class PageImage
{
    public PageImage(
        int pageNumber,
        int width,
        int height,
        int stride,
        PagePixelFormat format,
        int dpi,
        ReadOnlyMemory<byte> pixels)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);

        var minStride = (long)width * BytesPerPixel(format);
        if (stride < minStride)
        {
            throw new ArgumentOutOfRangeException(nameof(stride), stride, $"Stride must be at least {minStride} bytes.");
        }

        if (pixels.Length < (long)stride * height)
        {
            throw new ArgumentException("Pixel buffer is smaller than stride * height.", nameof(pixels));
        }

        PageNumber = pageNumber;
        Width = width;
        Height = height;
        Stride = stride;
        Format = format;
        Dpi = dpi;
        Pixels = pixels;
    }

    // 1-based.
    public int PageNumber { get; }
    public int Width { get; }
    public int Height { get; }
    public int Stride { get; }
    public PagePixelFormat Format { get; }
    public int Dpi { get; }
    public ReadOnlyMemory<byte> Pixels { get; }

    public static int BytesPerPixel(PagePixelFormat format) => format switch
    {
        PagePixelFormat.Gray8 => 1,
        PagePixelFormat.Bgra32 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown pixel format."),
    };
}
