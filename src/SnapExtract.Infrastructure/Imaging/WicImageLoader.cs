using System.IO;
using System.Security.Cryptography;
using SnapExtract.Application.Errors;
using SnapExtract.Application.Import;
using SnapExtract.Core.Abstractions;
using SnapExtract.Core.Documents;

namespace SnapExtract.Infrastructure.Imaging;

/// <summary>Loads PNG, JPEG, TIFF and BMP files through Windows Imaging Component into decoded <see cref="PageImage"/> pages.</summary>
public sealed class WicImageLoader : IDocumentLoader
{
    private readonly ImageImportLimits _limits;

    public WicImageLoader(ImageImportLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        _limits = limits;
    }

    public bool CanLoad(string filePath) => ImageFormats.IsSupported(filePath);

    public Task<IPageSource> OpenAsync(string filePath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var fileName = Path.GetFileName(filePath);
        if (string.IsNullOrWhiteSpace(fileName) || !CanLoad(filePath))
        {
            throw ImportErrors.Unsupported(string.IsNullOrWhiteSpace(fileName) ? filePath : fileName);
        }

        // Whole open runs off the caller's thread: file open on a slow or network drive must not block the UI.
        return Task.Run(() => OpenCoreAsync(filePath, fileName, cancellationToken), cancellationToken);
    }

    private async Task<IPageSource> OpenCoreAsync(string filePath, string fileName, CancellationToken cancellationToken)
    {
        // Read once: no file lock while the document is open, and the hash matches what is decoded.
        var encoded = await ReadFileAsync(filePath, fileName, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        var frameCount = WicDecoder.Probe(encoded, fileName, _limits);
        var hash = Convert.ToHexStringLower(SHA256.HashData(encoded));

        // Display name only: the full path stays out of SourceDocument (privacy design).
        var document = new SourceDocument(Guid.NewGuid(), fileName, DocumentKind.Image, frameCount, hash);
        return new WicPageSource(document, encoded, _limits);
    }

    private async Task<byte[]> ReadFileAsync(string filePath, string fileName, CancellationToken cancellationToken)
    {
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.Read,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
            };

            await using var stream = new FileStream(filePath, options);
            var length = stream.Length;
            if (length == 0)
            {
                throw ImportErrors.Empty(fileName);
            }

            if (length > _limits.MaxFileBytes || length > Array.MaxLength)
            {
                throw ImportErrors.FileTooLarge(fileName, Math.Min(_limits.MaxFileBytes, Array.MaxLength));
            }

            var buffer = GC.AllocateUninitializedArray<byte>((int)length);
            await stream.ReadExactlyAsync(buffer, cancellationToken).ConfigureAwait(false);
            return buffer;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw ImportErrors.NotFound(fileName, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw ImportErrors.AccessDenied(fileName, ex);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException)
        {
            // Sharing violations, unavailable drives, files truncated while reading, malformed paths.
            throw ImportErrors.ReadFailed(fileName, ex);
        }
    }
}
