namespace SnapExtract.Application.Errors;

// Import subset of the spec §11 categories; ImageTooLarge and FileReadFailed cover the import limits and non-permission I/O failures.
public enum AppErrorCode
{
    UnsupportedFile,
    FileNotFound,
    FileAccessDenied,
    FileReadFailed,
    InvalidImage,
    ImageTooLarge,
}
