using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapExtract.Application.Errors;
using SnapExtract.Core.Documents;

namespace SnapExtract.Infrastructure.Imaging;

// WIC through WPF imaging; WIC types never leave this class, callers only see PageImage.
internal static class WicDecoder
{
    // No colour-profile transform and no format change at decode time: pixels stay as stored, conversion happens once below.
    private const BitmapCreateOptions CreateOptions = BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile;

    // WIC reports 96 when a file stores no resolution; implausible values (e.g. JPEG aspect-ratio-only density) also fall back to it.
    private const int FallbackDpi = 96;
    private const int MinPlausibleDpi = 10;
    private const int MaxPlausibleDpi = 9600;

    /// <summary>Validates the container and first-frame size without decoding pixels; returns the frame count.</summary>
    public static int Probe(byte[] encoded, string fileName, ImageImportLimits limits)
    {
        using var stream = new MemoryStream(encoded, writable: false);
        var decoder = CreateDecoder(stream, fileName);
        try
        {
            var frameCount = decoder.Frames.Count;
            if (frameCount == 0)
            {
                throw ImportErrors.Invalid(fileName);
            }

            var first = decoder.Frames[0];
            ValidateSize(first.PixelWidth, first.PixelHeight, fileName, limits);
            return frameCount;
        }
        catch (Exception ex) when (IsDecodeFailure(ex))
        {
            throw ImportErrors.Invalid(fileName, ex);
        }
    }

    /// <summary>Decodes one 1-based frame into a tightly packed Gray8 or Bgra32 buffer.</summary>
    public static PageImage Decode(byte[] encoded, int pageNumber, string fileName, ImageImportLimits limits)
    {
        using var stream = new MemoryStream(encoded, writable: false);
        var decoder = CreateDecoder(stream, fileName);
        try
        {
            if (pageNumber > decoder.Frames.Count)
            {
                throw ImportErrors.Invalid(fileName);
            }

            var frame = decoder.Frames[pageNumber - 1];
            var width = frame.PixelWidth;
            var height = frame.PixelHeight;
            ValidateSize(width, height, fileName, limits);

            var format = IsGrayscale(frame) ? PagePixelFormat.Gray8 : PagePixelFormat.Bgra32;
            var target = format == PagePixelFormat.Gray8 ? PixelFormats.Gray8 : PixelFormats.Bgra32;

            // Converter streams decode + conversion straight into the destination buffer: one full-size allocation per page.
            BitmapSource source = frame.Format == target ? frame : new FormatConvertedBitmap(frame, target, null, 0);
            var stride = width * PageImage.BytesPerPixel(format);
            var pixels = GC.AllocateUninitializedArray<byte>(checked(stride * height));
            source.CopyPixels(pixels, stride, 0);

            return new PageImage(pageNumber, width, height, stride, format, ResolveDpi(frame.DpiX), pixels);
        }
        catch (OutOfMemoryException ex)
        {
            throw ImportErrors.OutOfMemory(fileName, ex);
        }
        catch (Exception ex) when (IsDecodeFailure(ex))
        {
            throw ImportErrors.Invalid(fileName, ex);
        }
    }

    private static BitmapDecoder CreateDecoder(Stream stream, string fileName)
    {
        BitmapDecoder decoder;
        try
        {
            // CacheOption.None: frames decode lazily from the stream, so headers can be checked before pixels are allocated.
            decoder = BitmapDecoder.Create(stream, CreateOptions, BitmapCacheOption.None);
        }
        catch (Exception ex) when (IsDecodeFailure(ex))
        {
            throw ImportErrors.Invalid(fileName, ex);
        }

        // WIC picks the codec from content, so other installed codecs (GIF, ICO, HEIF, camera RAW) must be rejected here.
        if (decoder is not (PngBitmapDecoder or JpegBitmapDecoder or TiffBitmapDecoder or BmpBitmapDecoder))
        {
            throw ImportErrors.Unsupported(fileName);
        }

        return decoder;
    }

    private static void ValidateSize(int width, int height, string fileName, ImageImportLimits limits)
    {
        if (width <= 0 || height <= 0)
        {
            throw ImportErrors.Invalid(fileName);
        }

        // Bgra32 is the largest output format; the buffer must also fit a single .NET array.
        var maxBufferBytes = (long)width * height * PageImage.BytesPerPixel(PagePixelFormat.Bgra32);
        if (width > limits.MaxSidePixels
            || height > limits.MaxSidePixels
            || (long)width * height > limits.MaxPixelCount
            || maxBufferBytes > Array.MaxLength)
        {
            throw ImportErrors.DimensionsTooLarge(fileName, width, height, limits.MaxSidePixels, limits.MaxPixelCount);
        }
    }

    private static bool IsGrayscale(BitmapSource frame)
    {
        var format = frame.Format;
        if (format == PixelFormats.Gray8 || format == PixelFormats.Gray16 || format == PixelFormats.Gray32Float
            || format == PixelFormats.Gray4 || format == PixelFormats.Gray2 || format == PixelFormats.BlackWhite)
        {
            return true;
        }

        // Scanned BMP/TIFF often store grey as an opaque grey palette; Gray8 then keeps the values exactly at a quarter of the memory.
        return frame.Palette is { } palette
               && palette.Colors.All(c => c.A == byte.MaxValue && c.R == c.G && c.G == c.B);
    }

    // PageImage carries one DPI: for non-square pixels the horizontal value is kept.
    private static int ResolveDpi(double dpiX)
    {
        var dpi = Math.Round(dpiX);
        return double.IsFinite(dpi) && dpi >= MinPlausibleDpi && dpi <= MaxPlausibleDpi ? (int)dpi : FallbackDpi;
    }

    // Exception types WIC/WPF raise for malformed or truncated content; DocumentImportException passes through untouched.
    private static bool IsDecodeFailure(Exception ex)
        => ex is NotSupportedException or FormatException or COMException or ArgumentException
            or OverflowException or IOException or InvalidOperationException;
}
