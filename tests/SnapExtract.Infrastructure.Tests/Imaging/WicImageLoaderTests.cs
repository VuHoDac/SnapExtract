using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapExtract.Application.Errors;
using SnapExtract.Core.Documents;
using SnapExtract.Infrastructure.Imaging;
using Xunit;

namespace SnapExtract.Infrastructure.Tests.Imaging;

// All images are synthetic, generated in memory and written to a per-test temp folder.
public sealed class WicImageLoaderTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "SnapExtract.Tests", Guid.NewGuid().ToString("N"));
    private readonly WicImageLoader _loader = new(new ImageImportLimits());

    public WicImageLoaderTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Png_Bgra32_RoundTripsPixelsDimensionsAndDpi()
    {
        byte[] pixels =
        [
            10, 20, 30, 255, 40, 50, 60, 255, 70, 80, 90, 255,
            1, 2, 3, 255, 4, 5, 6, 255, 7, 8, 9, 255,
        ];
        var path = Write("color.png", Encode(new PngBitmapEncoder(), Bitmap(PixelFormats.Bgra32, 3, 2, pixels, dpi: 300)));

        var page = await LoadFirstPageAsync(path);

        Assert.Equal(3, page.Width);
        Assert.Equal(2, page.Height);
        Assert.Equal(PagePixelFormat.Bgra32, page.Format);
        Assert.Equal(12, page.Stride);
        Assert.Equal(300, page.Dpi);
        Assert.Equal(pixels, page.Pixels.ToArray());
    }

    [Fact]
    public async Task Png_Gray8_StaysGray8()
    {
        byte[] pixels = [0, 64, 128, 255];
        var path = Write("gray.png", Encode(new PngBitmapEncoder(), Bitmap(PixelFormats.Gray8, 2, 2, pixels)));

        var page = await LoadFirstPageAsync(path);

        Assert.Equal(PagePixelFormat.Gray8, page.Format);
        Assert.Equal(2, page.Stride);
        Assert.Equal(pixels, page.Pixels.ToArray());
    }

    [Fact]
    public async Task Bmp_Bgr24_ConvertsToOpaqueBgra32()
    {
        byte[] pixels = [10, 20, 30, 40, 50, 60];
        var path = Write("old.bmp", Encode(new BmpBitmapEncoder(), Bitmap(PixelFormats.Bgr24, 2, 1, pixels)));

        var page = await LoadFirstPageAsync(path);

        Assert.Equal(PagePixelFormat.Bgra32, page.Format);
        Assert.Equal(new byte[] { 10, 20, 30, 255, 40, 50, 60, 255 }, page.Pixels.ToArray());
    }

    [Fact]
    public async Task Jpeg_DecodesWithOriginalDimensions()
    {
        var pixels = Enumerable.Repeat((byte)200, 16 * 8 * 3).ToArray();
        var path = Write("photo.jpg", Encode(new JpegBitmapEncoder(), Bitmap(PixelFormats.Bgr24, 16, 8, pixels)));

        var page = await LoadFirstPageAsync(path);

        Assert.Equal(16, page.Width);
        Assert.Equal(8, page.Height);
        Assert.Equal(16 * 4, page.Stride);
        Assert.Equal(16 * 4 * 8, page.Pixels.Length);
    }

    [Fact]
    public async Task MultiFrameTiff_ReportsEveryFrameAndRendersEachOnDemand()
    {
        var path = Write(
            "fax.tiff",
            Encode(
                new TiffBitmapEncoder(),
                Bitmap(PixelFormats.Gray8, 3, 2, new byte[6]),
                Bitmap(PixelFormats.Gray8, 5, 4, new byte[20])));

        await using var source = await _loader.OpenAsync(path, TestContext.Current.CancellationToken);
        var second = await source.RenderPageAsync(2, 300, TestContext.Current.CancellationToken);

        Assert.Equal(2, source.Document.PageCount);
        Assert.Equal(2, second.PageNumber);
        Assert.Equal(5, second.Width);
        Assert.Equal(4, second.Height);
    }

    [Fact]
    public async Task Document_KeepsFileNameOnlyAndHashesFileContent()
    {
        var bytes = Encode(new PngBitmapEncoder(), Bitmap(PixelFormats.Gray8, 1, 1, [42]));
        var path = Write("receipt.png", bytes);

        await using var source = await _loader.OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal("receipt.png", source.Document.DisplayName);
        Assert.Equal(DocumentKind.Image, source.Document.Kind);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), source.Document.ContentSha256);
    }

    [Fact]
    public async Task CorruptFile_IsInvalidImage()
    {
        var path = Write("broken.png", [0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4, 5, 6, 7, 8]);

        var ex = await Assert.ThrowsAsync<DocumentImportException>(() => LoadFirstPageAsync(path));

        Assert.Equal(AppErrorCode.InvalidImage, ex.Code);
    }

    [Fact]
    public async Task EmptyFile_IsInvalidImage()
    {
        var path = Write("empty.png", []);

        var ex = await Assert.ThrowsAsync<DocumentImportException>(() => LoadFirstPageAsync(path));

        Assert.Equal(AppErrorCode.InvalidImage, ex.Code);
    }

    [Fact]
    public async Task OtherWicFormatBehindSupportedExtension_IsUnsupported()
    {
        var gif = Encode(new GifBitmapEncoder(), Bitmap(PixelFormats.Indexed8, 1, 1, [0], palette: BitmapPalettes.Gray256));
        var path = Write("disguised.png", gif);

        var ex = await Assert.ThrowsAsync<DocumentImportException>(() => LoadFirstPageAsync(path));

        Assert.Equal(AppErrorCode.UnsupportedFile, ex.Code);
    }

    [Fact]
    public async Task UnsupportedExtension_IsUnsupported()
    {
        var path = Write("notes.txt", [1, 2, 3]);

        var ex = await Assert.ThrowsAsync<DocumentImportException>(() => LoadFirstPageAsync(path));

        Assert.Equal(AppErrorCode.UnsupportedFile, ex.Code);
    }

    [Fact]
    public async Task MissingFile_IsFileNotFound()
    {
        var ex = await Assert.ThrowsAsync<DocumentImportException>(() => LoadFirstPageAsync(Path.Combine(_directory, "missing.png")));

        Assert.Equal(AppErrorCode.FileNotFound, ex.Code);
    }

    [Fact]
    public async Task OversizedDimensions_AreRejectedBeforeDecoding()
    {
        var loader = new WicImageLoader(new ImageImportLimits { MaxSidePixels = 2 });
        var path = Write("wide.png", Encode(new PngBitmapEncoder(), Bitmap(PixelFormats.Gray8, 3, 1, new byte[3])));

        var ex = await Assert.ThrowsAsync<DocumentImportException>(
            () => loader.OpenAsync(path, TestContext.Current.CancellationToken));

        Assert.Equal(AppErrorCode.ImageTooLarge, ex.Code);
    }

    [Fact]
    public async Task OversizedFile_IsRejected()
    {
        var loader = new WicImageLoader(new ImageImportLimits { MaxFileBytes = 8 });
        var path = Write("big.png", Encode(new PngBitmapEncoder(), Bitmap(PixelFormats.Gray8, 1, 1, [0])));

        var ex = await Assert.ThrowsAsync<DocumentImportException>(
            () => loader.OpenAsync(path, TestContext.Current.CancellationToken));

        Assert.Equal(AppErrorCode.ImageTooLarge, ex.Code);
    }

    private async Task<PageImage> LoadFirstPageAsync(string path)
    {
        await using var source = await _loader.OpenAsync(path, TestContext.Current.CancellationToken);
        return await source.RenderPageAsync(1, 300, TestContext.Current.CancellationToken);
    }

    private string Write(string fileName, byte[] bytes)
    {
        var path = Path.Combine(_directory, fileName);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static BitmapSource Bitmap(PixelFormat format, int width, int height, byte[] pixels, double dpi = 96, BitmapPalette? palette = null)
        => BitmapSource.Create(width, height, dpi, dpi, format, palette, pixels, (width * format.BitsPerPixel + 7) / 8);

    private static byte[] Encode(BitmapEncoder encoder, params BitmapSource[] frames)
    {
        foreach (var frame in frames)
        {
            encoder.Frames.Add(BitmapFrame.Create(frame));
        }

        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
