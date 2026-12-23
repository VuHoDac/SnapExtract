namespace SnapExtract.Application.Import;

/// <summary>Image file types SnapExtract imports; the single source for loaders and the file picker filter.</summary>
public static class ImageFormats
{
    public static IReadOnlyList<string> Extensions { get; } = [".png", ".jpg", ".jpeg", ".tif", ".tiff", ".bmp"];

    /// <summary>Returns true if the file extension is a supported image type (case-insensitive).</summary>
    public static bool IsSupported(string filePath)
        => !string.IsNullOrWhiteSpace(filePath)
           && Extensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase);
}
