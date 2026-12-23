namespace SnapExtract.Infrastructure.Imaging;

// Checked before any pixel buffer is allocated; at the defaults a decoded Bgra32 page is at most 400 MB.
public sealed record ImageImportLimits
{
    public long MaxFileBytes
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 200L * 1024 * 1024;

    public int MaxSidePixels
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 32_768;

    public long MaxPixelCount
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 100_000_000;
}
