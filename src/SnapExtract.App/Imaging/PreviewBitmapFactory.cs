using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapExtract.Core.Documents;

namespace SnapExtract.App.Imaging;

internal static class PreviewBitmapFactory
{
    // Fixed 96 DPI for display: 100% zoom is one image pixel per device-independent pixel, whatever DPI the file records.
    private const double DisplayDpi = 96;

    /// <summary>Builds a frozen bitmap (safe to create off the UI thread); WPF copies the pixels once into its own bitmap.</summary>
    public static BitmapSource Create(PageImage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var format = page.Format == PagePixelFormat.Gray8 ? PixelFormats.Gray8 : PixelFormats.Bgra32;

        // Loader buffers are whole arrays, so this normally avoids an extra managed copy.
        var pixels = MemoryMarshal.TryGetArray(page.Pixels, out var segment) && segment.Offset == 0 && segment.Array is not null
            ? segment.Array
            : page.Pixels.ToArray();

        var bitmap = BitmapSource.Create(page.Width, page.Height, DisplayDpi, DisplayDpi, format, null, pixels, page.Stride);
        bitmap.Freeze();
        return bitmap;
    }
}
