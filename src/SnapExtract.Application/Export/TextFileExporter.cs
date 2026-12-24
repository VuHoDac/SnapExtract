using System.Text;

namespace SnapExtract.Application.Export;

public sealed class TextFileExporter
{
    /// <summary>Writes the text as UTF-8 with Windows line breaks; if writing fails, an existing file at the path is left unchanged.</summary>
    public async Task SaveAsync(string filePath, string text, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(text);

        // Write beside the target -> replace it only once the content is complete.
        var temporaryPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryPath, text.ReplaceLineEndings("\r\n"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken)
                .ConfigureAwait(false);
            File.Move(temporaryPath, filePath, overwrite: true);
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }
    }

    // Best effort: a cleanup failure must not hide the original error.
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
