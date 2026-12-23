using System.Globalization;

namespace SnapExtract.Application.Errors;

/// <summary>User-facing import errors, shared by the import service and the document loaders.</summary>
public static class ImportErrors
{
    private const string SupportedFormats = "PNG, JPEG, TIFF or BMP";

    public static DocumentImportException Unsupported(string fileName)
        => new(AppErrorCode.UnsupportedFile, $"\"{fileName}\" is not a supported image file. Open a {SupportedFormats} image.");

    public static DocumentImportException NotFound(string fileName, Exception? innerException = null)
        => new(AppErrorCode.FileNotFound, $"\"{fileName}\" could not be found. It may have been moved or deleted.", innerException);

    public static DocumentImportException AccessDenied(string fileName, Exception? innerException = null)
        => new(AppErrorCode.FileAccessDenied, $"You do not have permission to open \"{fileName}\".", innerException);

    public static DocumentImportException ReadFailed(string fileName, Exception? innerException = null)
        => new(AppErrorCode.FileReadFailed, $"\"{fileName}\" could not be read. It may be open in another program or stored on a drive that is not available.", innerException);

    public static DocumentImportException Empty(string fileName)
        => new(AppErrorCode.InvalidImage, $"\"{fileName}\" is empty.");

    public static DocumentImportException Invalid(string fileName, Exception? innerException = null)
        => new(AppErrorCode.InvalidImage, $"\"{fileName}\" could not be opened as an image. The file may be damaged, or it is not a valid {SupportedFormats} file.", innerException);

    public static DocumentImportException FileTooLarge(string fileName, long maxBytes)
        => new(AppErrorCode.ImageTooLarge, $"\"{fileName}\" is larger than the {Megabytes(maxBytes)} MB file size limit.");

    public static DocumentImportException DimensionsTooLarge(string fileName, int width, int height, int maxSidePixels, long maxPixelCount)
        => new(
            AppErrorCode.ImageTooLarge,
            string.Format(
                CultureInfo.CurrentCulture,
                "\"{0}\" is {1:N0} × {2:N0} pixels, which exceeds the limit of {3:N0} pixels per side and {4:N0} megapixels in total.",
                fileName,
                width,
                height,
                maxSidePixels,
                maxPixelCount / 1_000_000));

    public static DocumentImportException OutOfMemory(string fileName, Exception? innerException = null)
        => new(AppErrorCode.ImageTooLarge, $"There is not enough memory to open \"{fileName}\".", innerException);

    private static string Megabytes(long bytes) => (bytes / (1024 * 1024)).ToString("N0", CultureInfo.CurrentCulture);
}
