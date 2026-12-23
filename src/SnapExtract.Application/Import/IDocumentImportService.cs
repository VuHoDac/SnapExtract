namespace SnapExtract.Application.Import;

public interface IDocumentImportService
{
    /// <summary>File extensions accepted by <see cref="ImportImageAsync"/>, including the leading dot.</summary>
    IReadOnlyList<string> SupportedImageExtensions { get; }

    /// <summary>Returns true if the file type can be imported; does not touch the file.</summary>
    bool CanImport(string filePath);

    /// <summary>Opens an image and decodes its first page. Failures surface as <see cref="Errors.DocumentImportException"/>.</summary>
    Task<ImportedDocument> ImportImageAsync(string filePath, CancellationToken cancellationToken);
}
