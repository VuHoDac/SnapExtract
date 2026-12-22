namespace SnapExtract.Core.Abstractions;

public interface IDocumentLoader
{
    /// <summary>Returns true if this loader handles the file type.</summary>
    bool CanLoad(string filePath);

    /// <summary>Opens the document; pages are rendered on demand through the returned source.</summary>
    Task<IPageSource> OpenAsync(string filePath, CancellationToken cancellationToken);
}
