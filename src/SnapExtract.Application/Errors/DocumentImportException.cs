namespace SnapExtract.Application.Errors;

// Message is user-facing: it may name the file, never its directory path or any document content.
public sealed class DocumentImportException : Exception
{
    public DocumentImportException(AppErrorCode code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }

    public AppErrorCode Code { get; }
}
